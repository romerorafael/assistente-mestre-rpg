using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using AssistenteMestre.Api.Infraestrutura;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AssistenteMestre.Api.Features.Contas;

public sealed record CadastroRequisicao(
    [property: Required(ErrorMessage = Mensagens.Obrigatorio)]
    [property: EmailAddress(ErrorMessage = "E-mail inválido.")]
    [property: MaxLength(Convite.TamanhoMaximoEmail, ErrorMessage = Mensagens.MuitoLongo)]
    string Email,
    [property: Required(ErrorMessage = Mensagens.Obrigatorio)]
    [property: MaxLength(256, ErrorMessage = Mensagens.MuitoLongo)]
    string Senha,
    [property: Required(ErrorMessage = Mensagens.Obrigatorio)]
    [property: MaxLength(100, ErrorMessage = Mensagens.MuitoLongo)]
    string Convite);

public sealed record LoginRequisicao(
    [property: Required(ErrorMessage = Mensagens.Obrigatorio)]
    [property: MaxLength(Convite.TamanhoMaximoEmail, ErrorMessage = Mensagens.MuitoLongo)]
    string Email,
    [property: Required(ErrorMessage = Mensagens.Obrigatorio)]
    [property: MaxLength(256, ErrorMessage = Mensagens.MuitoLongo)]
    string Senha);

internal static class Mensagens
{
    public const string Obrigatorio = "Campo obrigatório.";
    public const string MuitoLongo = "Texto longo demais.";
}

public sealed record UsuarioResposta(Guid Id, string Email);

public static class ContasEndpoints
{
    public static RouteGroupBuilder MapContas(this RouteGroupBuilder api)
    {
        var contas = api.MapGroup("/contas").WithTags("Contas");

        contas.MapPost("/cadastro", CadastrarAsync)
            .RequireRateLimiting(ContasServicos.PoliticaTentativas)
            .WithSummary("Cria a conta a partir de um convite válido.");

        contas.MapPost("/login", EntrarAsync)
            .RequireRateLimiting(ContasServicos.PoliticaTentativas)
            .WithSummary("Entra com e-mail e senha; a sessão fica num cookie.");

        contas.MapPost("/logout", SairAsync)
            .RequireAuthorization()
            .WithSummary("Encerra a sessão.");

        contas.MapGet("/eu", ObterUsuarioAtualAsync)
            .RequireAuthorization()
            .WithSummary("Dados da conta logada.");

        return contas;
    }

    private static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> CadastrarAsync(
        CadastroRequisicao requisicao,
        AppDbContext db,
        UserManager<Usuario> usuarios,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        var agora = relogio.GetUtcNow();
        var hash = Convite.CalcularHash(requisicao.Convite);
        var convite = await db.Convites.SingleOrDefaultAsync(c => c.TokenHash == hash, cancelamento);

        // A mesma mensagem para convite inexistente, usado, expirado ou de outro e-mail:
        // não revela qual parte falhou.
        if (convite is null || !convite.PodeSerUsadoPor(requisicao.Email, agora))
        {
            return ConviteInvalido();
        }

        await using var transacao = await db.Database.BeginTransactionAsync(cancelamento);

        // Marca o convite com uma condição no próprio UPDATE: se dois cadastros chegarem
        // juntos, só um altera a linha. Ler, conferir e salvar deixaria os dois passarem.
        var marcados = await db.Convites
            .Where(c => c.Id == convite.Id && c.UsadoEm == null)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.UsadoEm, agora), cancelamento);
        if (marcados == 0)
        {
            return ConviteInvalido();
        }

        var usuario = new Usuario
        {
            UserName = convite.Email,
            Email = convite.Email,
            EmailConfirmed = true, // o convite já provou o e-mail
        };
        var resultado = await usuarios.CreateAsync(usuario, requisicao.Senha);
        if (!resultado.Succeeded)
        {
            // Sem commit, a transação desfaz a marcação: o convite pode ser usado de novo.
            return TypedResults.ValidationProblem(
                resultado.Errors
                    .GroupBy(e => e.Code.Contains("Password", StringComparison.Ordinal) ? "Senha" : "Email")
                    .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()),
                title: "Dados inválidos.");
        }

        await transacao.CommitAsync(cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> EntrarAsync(
        LoginRequisicao requisicao,
        SignInManager<Usuario> login)
    {
        var resultado = await login.PasswordSignInAsync(
            Convite.NormalizarEmail(requisicao.Email),
            requisicao.Senha,
            isPersistent: true,
            lockoutOnFailure: true);

        if (resultado.Succeeded)
        {
            return TypedResults.NoContent();
        }

        // Escolha de usabilidade: avisar do bloqueio revela que a conta existe, mas
        // só depois de 5 erros, e o cadastro é por convite.
        return resultado.IsLockedOut
            ? TypedResults.Problem(
                statusCode: StatusCodes.Status429TooManyRequests,
                title: "Muitas tentativas. Tente de novo em alguns minutos.")
            : TypedResults.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "E-mail ou senha inválidos.");
    }

    private static async Task<NoContent> SairAsync(SignInManager<Usuario> login)
    {
        await login.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<UsuarioResposta>, UnauthorizedHttpResult>> ObterUsuarioAtualAsync(
        ClaimsPrincipal principal,
        UserManager<Usuario> usuarios)
    {
        var usuario = await usuarios.GetUserAsync(principal);
        return usuario is null
            ? TypedResults.Unauthorized()
            : TypedResults.Ok(new UsuarioResposta(usuario.Id, usuario.Email!));
    }

    private static ProblemHttpResult ConviteInvalido() =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "Convite inválido, expirado ou de outro e-mail.");
}
