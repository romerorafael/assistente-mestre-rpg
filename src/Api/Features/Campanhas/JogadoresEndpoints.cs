using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using AssistenteMestre.Api.Infraestrutura;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AssistenteMestre.Api.Features.Campanhas;

public sealed record JogadorRequisicao(
    [property: Required(ErrorMessage = "Informe o nome ou apelido.")]
    [property: MaxLength(Jogador.TamanhoMaximoNome, ErrorMessage = "Texto longo demais.")]
    string Nome);

public class DadosDoPersonagem
{
    public Guid JogadorId { get; set; }

    [Required(ErrorMessage = "Informe o nome.")]
    [MaxLength(Personagem.TamanhoMaximoNome, ErrorMessage = "Texto longo demais.")]
    public string Nome { get; set; } = string.Empty;

    [MaxLength(Personagem.TamanhoMaximoFicha, ErrorMessage = "Texto longo demais.")]
    public string? Ficha { get; set; }

    [MaxLength(Personagem.TamanhoMaximoHistoria, ErrorMessage = "Texto longo demais.")]
    public string? Historia { get; set; }
}

/// <summary>Os mesmos dados, mais a versão lida pela tela (controle otimista).</summary>
public sealed class AlteracaoDoPersonagem : DadosDoPersonagem
{
    public uint Versao { get; set; }
}

/// <summary>Formulário de leitura da ficha (multipart/form-data).</summary>
public sealed class EnvioDeFicha
{
    [Required(ErrorMessage = "Escolha um arquivo DOCX ou PDF.")]
    public IFormFile? Arquivo { get; set; }
}

public sealed record PersonagemResumo(Guid Id, string Nome);

public sealed record JogadorResposta(Guid Id, string Nome, PersonagemResumo[] Personagens);

public sealed record PersonagemResposta(
    Guid Id,
    Guid JogadorId,
    string Jogador,
    string Nome,
    string? Ficha,
    string? Historia,
    uint Versao,
    DateTimeOffset AtualizadoEm);

public static class JogadoresEndpoints
{
    /// <summary>Tetos contra uso acidental, não barreiras de segurança.</summary>
    public const int JogadoresPorCampanha = 20;

    public const int PersonagensPorCampanha = 50;

    public static RouteGroupBuilder MapJogadores(this RouteGroupBuilder api)
    {
        var campanha = api.MapGroup("/campanhas/{campanhaId:guid}").WithTags("Jogadores e personagens").RequireAuthorization();

        campanha.MapGet("/jogadores", ListarAsync)
            .WithSummary("Jogadores da campanha, cada um com os seus personagens.");
        campanha.MapPost("/jogadores", CriarJogadorAsync)
            .WithSummary("Cadastra um jogador (só o nome ou apelido).");
        campanha.MapPut("/jogadores/{jogadorId:guid}", RenomearJogadorAsync)
            .WithSummary("Troca o nome do jogador.");
        campanha.MapDelete("/jogadores/{jogadorId:guid}", ExcluirJogadorAsync)
            .WithSummary("Exclui o jogador e os personagens dele.");

        campanha.MapPost("/personagens", CriarPersonagemAsync)
            .WithSummary("Cria um personagem de um jogador da campanha.");
        campanha.MapGet("/personagens/{personagemId:guid}", ObterPersonagemAsync)
            .WithSummary("Um personagem, com a ficha atual.");
        campanha.MapPut("/personagens/{personagemId:guid}", AlterarPersonagemAsync)
            .WithSummary("Altera o personagem. Responde 409 se outra aba salvou antes.");
        campanha.MapDelete("/personagens/{personagemId:guid}", ExcluirPersonagemAsync)
            .WithSummary("Exclui o personagem.");

        var limiteDaRequisicao = ExtratorDeFicha.TamanhoMaximoBytes + (64 * 1024);
        campanha.MapPost("/personagens/{personagemId:guid}/ficha/leitura", LerFichaAsync)
            .DisableAntiforgery() // o CSRF já é validado pelo filtro do grupo /api (ProtecaoCsrf)
            .Accepts<EnvioDeFicha>("multipart/form-data")
            .WithMetadata(
                new RequestSizeLimitAttribute(limiteDaRequisicao),
                new RequestFormLimitsAttribute { MultipartBodyLengthLimit = limiteDaRequisicao })
            .WithSummary("Lê o texto de uma ficha em DOCX ou PDF para revisão. Não grava nada nem guarda o arquivo.");

        return campanha;
    }

    private static async Task<Results<Ok<JogadorResposta[]>, NotFound>> ListarAsync(
        Guid campanhaId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var jogadores = await db.Jogadores.AsNoTracking()
            .Where(j => j.CampanhaId == campanhaId)
            .OrderBy(j => j.CriadoEm)
            .ToListAsync(cancelamento);
        var personagens = await db.Personagens.AsNoTracking()
            .Where(p => p.CampanhaId == campanhaId)
            .OrderBy(p => p.CriadoEm)
            .Select(p => new { p.JogadorId, Resumo = new PersonagemResumo(p.Id, p.Nome) })
            .ToListAsync(cancelamento);

        return TypedResults.Ok(jogadores
            .Select(j => new JogadorResposta(
                j.Id, j.Nome, personagens.Where(p => p.JogadorId == j.Id).Select(p => p.Resumo).ToArray()))
            .ToArray());
    }

    private static async Task<Results<Created<JogadorResposta>, NotFound, ProblemHttpResult>> CriarJogadorAsync(
        Guid campanhaId,
        JogadorRequisicao requisicao,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (!await CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        if (await db.Jogadores.CountAsync(j => j.CampanhaId == campanhaId, cancelamento) >= JogadoresPorCampanha)
        {
            return Limite($"Limite de {JogadoresPorCampanha} jogadores por campanha atingido.");
        }

        var jogador = Jogador.Criar(campanhaId, requisicao.Nome, relogio.GetUtcNow());
        db.Jogadores.Add(jogador);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Created(
            $"/api/campanhas/{campanhaId}/jogadores/{jogador.Id}",
            new JogadorResposta(jogador.Id, jogador.Nome, []));
    }

    private static async Task<Results<NoContent, NotFound>> RenomearJogadorAsync(
        Guid campanhaId,
        Guid jogadorId,
        JogadorRequisicao requisicao,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancelamento)
    {
        if (!await CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var jogador = await db.Jogadores
            .SingleOrDefaultAsync(j => j.Id == jogadorId && j.CampanhaId == campanhaId, cancelamento);
        if (jogador is null)
        {
            return TypedResults.NotFound();
        }

        jogador.Renomear(requisicao.Nome);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> ExcluirJogadorAsync(
        Guid campanhaId, Guid jogadorId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        // Os personagens do jogador saem junto (cascade no banco).
        var excluidos = await db.Jogadores
            .Where(j => j.Id == jogadorId && j.CampanhaId == campanhaId)
            .ExecuteDeleteAsync(cancelamento);
        return excluidos == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Results<Created<PersonagemResposta>, NotFound, ValidationProblem, ProblemHttpResult>> CriarPersonagemAsync(
        Guid campanhaId,
        DadosDoPersonagem dados,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (!await CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var jogador = await JogadorDaCampanhaAsync(db, campanhaId, dados.JogadorId, cancelamento);
        if (jogador is null)
        {
            return JogadorInvalido();
        }

        if (await db.Personagens.CountAsync(p => p.CampanhaId == campanhaId, cancelamento) >= PersonagensPorCampanha)
        {
            return Limite($"Limite de {PersonagensPorCampanha} personagens por campanha atingido.");
        }

        var personagem = Personagem.Criar(campanhaId, jogador.Id, dados, relogio.GetUtcNow());
        db.Personagens.Add(personagem);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Created(
            $"/api/campanhas/{campanhaId}/personagens/{personagem.Id}",
            Resposta(personagem, jogador));
    }

    private static async Task<Results<Ok<PersonagemResposta>, NotFound>> ObterPersonagemAsync(
        Guid campanhaId, Guid personagemId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var encontrado = await db.Personagens.AsNoTracking()
            .Where(p => p.Id == personagemId && p.CampanhaId == campanhaId)
            .Join(db.Jogadores, p => p.JogadorId, j => j.Id, (p, j) => new { Personagem = p, Jogador = j })
            .SingleOrDefaultAsync(cancelamento);
        return encontrado is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(Resposta(encontrado.Personagem, encontrado.Jogador));
    }

    private static async Task<Results<Ok<PersonagemResposta>, NotFound, ValidationProblem, ProblemHttpResult>> AlterarPersonagemAsync(
        Guid campanhaId,
        Guid personagemId,
        AlteracaoDoPersonagem alteracao,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (!await CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var personagem = await db.Personagens
            .SingleOrDefaultAsync(p => p.Id == personagemId && p.CampanhaId == campanhaId, cancelamento);
        if (personagem is null)
        {
            return TypedResults.NotFound();
        }

        // O personagem pode mudar de jogador, mas só para um jogador desta campanha.
        var jogador = await JogadorDaCampanhaAsync(db, campanhaId, alteracao.JogadorId, cancelamento);
        if (jogador is null)
        {
            return JogadorInvalido();
        }

        db.Entry(personagem).Property(p => p.Versao).OriginalValue = alteracao.Versao;
        personagem.Alterar(jogador.Id, alteracao, relogio.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "O personagem foi alterado em outra aba ou janela. Copie o seu texto, recarregue a página e aplique de novo.");
        }

        return TypedResults.Ok(Resposta(personagem, jogador));
    }

    private static async Task<Results<NoContent, NotFound>> ExcluirPersonagemAsync(
        Guid campanhaId, Guid personagemId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var excluidos = await db.Personagens
            .Where(p => p.Id == personagemId && p.CampanhaId == campanhaId)
            .ExecuteDeleteAsync(cancelamento);
        return excluidos == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>
    /// Só lê: o texto volta para a tela, o mestre revisa e salva pela rota de alteração,
    /// com a versão (regra 10 e decisão 4 da fatia 8). O arquivo fica só na memória.
    /// </summary>
    private static async Task<Results<Ok<FichaExtraida>, NotFound, ValidationProblem>> LerFichaAsync(
        Guid campanhaId,
        Guid personagemId,
        [FromForm] EnvioDeFicha envio,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancelamento)
    {
        if (!await CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento)
            || !await db.Personagens.AnyAsync(p => p.Id == personagemId && p.CampanhaId == campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var arquivo = envio.Arquivo!;
        if (arquivo.Length == 0 || arquivo.Length > ExtratorDeFicha.TamanhoMaximoBytes)
        {
            return ErroNoArquivo(
                $"O arquivo precisa ter entre 1 byte e {ExtratorDeFicha.TamanhoMaximoBytes / (1024 * 1024)} MB.");
        }

        // Em memória: o DOCX é um zip e precisa voltar ao início, e nada vai para o disco.
        using var conteudo = new MemoryStream((int)arquivo.Length);
        await using (var envioAberto = arquivo.OpenReadStream())
        {
            await envioAberto.CopyToAsync(conteudo, cancelamento);
        }

        try
        {
            var inicio = conteudo.GetBuffer().AsSpan(0, (int)Math.Min(conteudo.Length, 1024));
            var formato = ExtratorDeFicha.Identificar(inicio);
            if (formato is null)
            {
                return ErroNoArquivo("O arquivo não é DOCX nem PDF.");
            }

            conteudo.Position = 0;
            return TypedResults.Ok(ExtratorDeFicha.Extrair(conteudo, formato.Value, cancelamento));
        }
        catch (FichaInvalidaException e)
        {
            return ErroNoArquivo(e.Message);
        }
    }

    /// <summary>
    /// A primeira barreira de toda rota: a campanha é do mestre logado (regra 1). Depois
    /// disso, jogador e personagem só são procurados dentro desta campanha.
    /// </summary>
    internal static Task<bool> CampanhaDoMestreAsync(
        AppDbContext db, ClaimsPrincipal principal, Guid campanhaId, CancellationToken cancelamento) =>
        db.Campanhas.AnyAsync(c => c.Id == campanhaId && c.MestreId == principal.IdDoMestre(), cancelamento);

    private static Task<Jogador?> JogadorDaCampanhaAsync(
        AppDbContext db, Guid campanhaId, Guid jogadorId, CancellationToken cancelamento) =>
        db.Jogadores.AsNoTracking().SingleOrDefaultAsync(j => j.Id == jogadorId && j.CampanhaId == campanhaId, cancelamento);

    private static PersonagemResposta Resposta(Personagem p, Jogador j) =>
        new(p.Id, j.Id, j.Nome, p.Nome, p.Ficha, p.Historia, p.Versao, p.AtualizadoEm);

    private static ValidationProblem JogadorInvalido() =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]> { ["JogadorId"] = ["Escolha um jogador desta campanha."] },
            title: "Dados inválidos.");

    private static ValidationProblem ErroNoArquivo(string mensagem) =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]> { ["Arquivo"] = [mensagem] },
            title: "Dados inválidos.");

    private static ProblemHttpResult Limite(string mensagem) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: mensagem);
}
