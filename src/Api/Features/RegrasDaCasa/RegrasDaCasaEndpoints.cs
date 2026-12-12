using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using AssistenteMestre.Api.Infraestrutura;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AssistenteMestre.Api.Features.RegrasDaCasa;

public sealed record NovaRegraDaCasa(
    [property: Required(ErrorMessage = "Escreva a regra.")]
    [property: MaxLength(RegraDaCasa.TamanhoMaximoTexto, ErrorMessage = "Regra longa demais.")]
    string Texto,
    Guid? CampanhaId = null);

public sealed record TextoDaRegra(
    [property: Required(ErrorMessage = "Escreva a regra.")]
    [property: MaxLength(RegraDaCasa.TamanhoMaximoTexto, ErrorMessage = "Regra longa demais.")]
    string Texto);

public sealed record RegraDaCasaResposta(Guid Id, string Texto, Guid? CampanhaId);

/// <summary>Regras de um escopo e quanto do limite de caracteres elas já usam.</summary>
public sealed record RegrasDaCasaResposta(RegraDaCasaResposta[] Regras, int CaracteresUsados, int CaracteresPermitidos);

public static class RegrasDaCasaEndpoints
{
    public static RouteGroupBuilder MapRegrasDaCasa(this RouteGroupBuilder api)
    {
        var regras = api.MapGroup("/regras-da-casa").WithTags("Regras da casa").RequireAuthorization();

        regras.MapGet("/", ListarAsync)
            .WithSummary("Regras da biblioteca ou, com campanhaId, só as daquela campanha.");
        regras.MapPost("/", CriarAsync)
            .WithSummary("Cria uma regra da casa na biblioteca ou numa campanha.");
        regras.MapPut("/{id:guid}", AlterarAsync)
            .WithSummary("Altera o texto da regra.");
        regras.MapDelete("/{id:guid}", ExcluirAsync)
            .WithSummary("Exclui a regra.");

        return regras;
    }

    /// <summary>
    /// Regras que valem numa consulta: as da biblioteca sempre e, com campanha, também as
    /// dela. Primeiro as da biblioteca, depois as da campanha, cada grupo na ordem de criação.
    /// A campanha já deve ter sido conferida como do mestre.
    /// </summary>
    public static Task<List<RegraDaCasa>> AplicaveisAsync(
        AppDbContext db, Guid mestreId, Guid? campanhaId, CancellationToken cancelamento) =>
        db.RegrasDaCasa.AsNoTracking()
            .Where(r => r.MestreId == mestreId && (r.CampanhaId == null || r.CampanhaId == campanhaId))
            .OrderBy(r => r.CampanhaId != null)
            .ThenBy(r => r.CriadaEm)
            .ToListAsync(cancelamento);

    private static async Task<Results<Ok<RegrasDaCasaResposta>, NotFound>> ListarAsync(
        Guid? campanhaId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        if (!await EscopoDoMestreAsync(db, mestreId, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var regras = await DoEscopo(db, mestreId, campanhaId).OrderBy(r => r.CriadaEm).ToListAsync(cancelamento);
        return TypedResults.Ok(new RegrasDaCasaResposta(
            regras.Select(Resposta).ToArray(),
            regras.Sum(r => r.Texto.Length),
            RegraDaCasa.CaracteresPorEscopo));
    }

    private static async Task<Results<Created<RegraDaCasaResposta>, NotFound, ProblemHttpResult>> CriarAsync(
        NovaRegraDaCasa nova, ClaimsPrincipal principal, AppDbContext db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        if (!await EscopoDoMestreAsync(db, mestreId, nova.CampanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var regra = RegraDaCasa.Criar(mestreId, nova.CampanhaId, nova.Texto, relogio.GetUtcNow());
        if (await PassaDoLimiteAsync(db, mestreId, nova.CampanhaId, regra.Texto.Length, ignorar: null, cancelamento))
        {
            return LimiteAtingido(nova.CampanhaId);
        }

        db.RegrasDaCasa.Add(regra);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Created($"/api/regras-da-casa/{regra.Id}", Resposta(regra));
    }

    private static async Task<Results<Ok<RegraDaCasaResposta>, NotFound, ProblemHttpResult>> AlterarAsync(
        Guid id, TextoDaRegra texto, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        var regra = await db.RegrasDaCasa.SingleOrDefaultAsync(r => r.Id == id && r.MestreId == mestreId, cancelamento);
        if (regra is null)
        {
            return TypedResults.NotFound();
        }

        if (await PassaDoLimiteAsync(db, mestreId, regra.CampanhaId, texto.Texto.Trim().Length, ignorar: id, cancelamento))
        {
            return LimiteAtingido(regra.CampanhaId);
        }

        regra.Alterar(texto.Texto);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(Resposta(regra));
    }

    private static async Task<Results<NoContent, NotFound>> ExcluirAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        var excluidas = await db.RegrasDaCasa
            .Where(r => r.Id == id && r.MestreId == mestreId)
            .ExecuteDeleteAsync(cancelamento);
        return excluidas == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>Sem campanha é a biblioteca, que sempre existe. Campanha de outro mestre é inexistente.</summary>
    private static async Task<bool> EscopoDoMestreAsync(
        AppDbContext db, Guid mestreId, Guid? campanhaId, CancellationToken cancelamento) =>
        campanhaId is null || await db.Campanhas.AnyAsync(c => c.Id == campanhaId && c.MestreId == mestreId, cancelamento);

    private static IQueryable<RegraDaCasa> DoEscopo(AppDbContext db, Guid mestreId, Guid? campanhaId) =>
        db.RegrasDaCasa.Where(r => r.MestreId == mestreId && r.CampanhaId == campanhaId);

    /// <summary>
    /// Conferência simples: duas gravações simultâneas podem passar do limite por uma regra.
    /// Aceitável com um ou dois usuários; o limite protege o contexto da IA, não a segurança.
    /// </summary>
    private static async Task<bool> PassaDoLimiteAsync(
        AppDbContext db, Guid mestreId, Guid? campanhaId, int tamanhoNovo, Guid? ignorar, CancellationToken cancelamento)
    {
        var usados = await DoEscopo(db, mestreId, campanhaId)
            .Where(r => r.Id != ignorar)
            .SumAsync(r => r.Texto.Length, cancelamento);
        return usados + tamanhoNovo > RegraDaCasa.CaracteresPorEscopo;
    }

    private static ProblemHttpResult LimiteAtingido(Guid? campanhaId) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: $"As regras da {(campanhaId is null ? "biblioteca" : "campanha")} passariam de {RegraDaCasa.CaracteresPorEscopo} caracteres, "
                + "o espaço que a IA local consegue ler junto dos livros. Resuma ou exclua alguma regra.");

    private static RegraDaCasaResposta Resposta(RegraDaCasa r) => new(r.Id, r.Texto, r.CampanhaId);
}
