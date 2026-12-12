using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using AssistenteMestre.Api.Infraestrutura;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AssistenteMestre.Api.Features.Campanhas;

public class DadosDoElemento
{
    // EnumDataType recusa um número fora da lista ("Tipo": 99), que o conversor aceitaria.
    [EnumDataType(typeof(TipoDeElemento), ErrorMessage = "Tipo inválido.")]
    public TipoDeElemento Tipo { get; set; }

    [Required(ErrorMessage = "Informe o nome.")]
    [MaxLength(ElementoDaHistoria.TamanhoMaximoNome, ErrorMessage = "Texto longo demais.")]
    public string Nome { get; set; } = string.Empty;

    [MaxLength(ElementoDaHistoria.TamanhoMaximoDescricao, ErrorMessage = "Texto longo demais.")]
    public string? Descricao { get; set; }

    [EnumDataType(typeof(SituacaoDoElemento), ErrorMessage = "Situação inválida.")]
    public SituacaoDoElemento Situacao { get; set; }
}

/// <summary>Os mesmos dados, mais a versão lida pela tela (controle otimista).</summary>
public sealed class AlteracaoDoElemento : DadosDoElemento
{
    public uint Versao { get; set; }
}

public sealed record ElementoResposta(
    Guid Id,
    TipoDeElemento Tipo,
    string Nome,
    string? Descricao,
    SituacaoDoElemento Situacao,
    uint Versao,
    DateTimeOffset AtualizadoEm);

public static class ElementosEndpoints
{
    /// <summary>Teto contra uso acidental, não barreira de segurança.</summary>
    public const int ElementosPorCampanha = 200;

    public static RouteGroupBuilder MapElementos(this RouteGroupBuilder api)
    {
        var elementos = api.MapGroup("/campanhas/{campanhaId:guid}/elementos")
            .WithTags("Elementos da história")
            .RequireAuthorization();

        elementos.MapGet("/", ListarAsync)
            .WithSummary("Elementos da história da campanha, por tipo e nome.");
        elementos.MapPost("/", CriarAsync)
            .WithSummary("Cria um elemento da história.");
        elementos.MapPut("/{elementoId:guid}", AlterarAsync)
            .WithSummary("Altera o elemento. Responde 409 se outra aba salvou antes.");
        elementos.MapDelete("/{elementoId:guid}", ExcluirAsync)
            .WithSummary("Exclui o elemento.");

        return elementos;
    }

    private static async Task<Results<Ok<ElementoResposta[]>, NotFound>> ListarAsync(
        Guid campanhaId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        // Ordenação final no C#: a ordem alfabética do PostgreSQL depende da collation do banco,
        // e a da tela deve ser a mesma no notebook e no CI.
        var elementos = await db.ElementosDaHistoria.AsNoTracking()
            .Where(e => e.CampanhaId == campanhaId)
            .ToListAsync(cancelamento);
        return TypedResults.Ok(elementos
            .OrderBy(e => e.Tipo)
            .ThenBy(e => e.Nome, StringComparer.Create(new System.Globalization.CultureInfo("pt-BR"), ignoreCase: true))
            .ThenBy(e => e.CriadoEm)
            .Select(Resposta)
            .ToArray());
    }

    private static async Task<Results<Created<ElementoResposta>, NotFound, ProblemHttpResult>> CriarAsync(
        Guid campanhaId,
        DadosDoElemento dados,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        if (await db.ElementosDaHistoria.CountAsync(e => e.CampanhaId == campanhaId, cancelamento) >= ElementosPorCampanha)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: $"Limite de {ElementosPorCampanha} elementos por campanha atingido.");
        }

        var elemento = ElementoDaHistoria.Criar(campanhaId, dados, relogio.GetUtcNow());
        db.ElementosDaHistoria.Add(elemento);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Created($"/api/campanhas/{campanhaId}/elementos/{elemento.Id}", Resposta(elemento));
    }

    private static async Task<Results<Ok<ElementoResposta>, NotFound, ProblemHttpResult>> AlterarAsync(
        Guid campanhaId,
        Guid elementoId,
        AlteracaoDoElemento alteracao,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var elemento = await db.ElementosDaHistoria
            .SingleOrDefaultAsync(e => e.Id == elementoId && e.CampanhaId == campanhaId, cancelamento);
        if (elemento is null)
        {
            return TypedResults.NotFound();
        }

        db.Entry(elemento).Property(e => e.Versao).OriginalValue = alteracao.Versao;
        elemento.Alterar(alteracao, relogio.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "O elemento foi alterado em outra aba ou janela. Copie o seu texto, recarregue a página e aplique de novo.");
        }

        return TypedResults.Ok(Resposta(elemento));
    }

    private static async Task<Results<NoContent, NotFound>> ExcluirAsync(
        Guid campanhaId, Guid elementoId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var excluidos = await db.ElementosDaHistoria
            .Where(e => e.Id == elementoId && e.CampanhaId == campanhaId)
            .ExecuteDeleteAsync(cancelamento);
        return excluidos == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static ElementoResposta Resposta(ElementoDaHistoria e) =>
        new(e.Id, e.Tipo, e.Nome, e.Descricao, e.Situacao, e.Versao, e.AtualizadoEm);
}
