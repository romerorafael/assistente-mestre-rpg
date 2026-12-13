using System.Security.Claims;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Consulta;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Encerramento;

/// <summary>
/// As propostas guardadas, os itens que não passaram na conferência e os cortes feitos na lista
/// de elementos enviada à IA.
/// </summary>
public sealed record PropostasDoEncerramento(PropostaResposta[] Propostas, int Descartadas, string[] Avisos);

public static class EncerramentoEndpoints
{
    public static RouteGroupBuilder MapEncerramento(this RouteGroupBuilder api)
    {
        var encerramento = api.MapGroup("/campanhas/{campanhaId:guid}/sessoes/{sessaoId:guid}")
            .WithTags("Encerramento")
            .RequireAuthorization();
        encerramento.MapPost("/propostas", GerarAsync)
            .WithSummary("Pede à IA propostas a partir do resumo da sessão (ADR 0017). Nada muda na campanha.");
        return encerramento;
    }

    private static async Task<Results<Ok<PropostasDoEncerramento>, NotFound, ProblemHttpResult>> GerarAsync(
        Guid campanhaId,
        Guid sessaoId,
        ClaimsPrincipal principal,
        AppDbContext db,
        IModeloDeLinguagem modelo,
        IOptions<EncerramentoOpcoes> opcoes,
        IOptions<PreparacaoOpcoes> opcoesDaPreparacao,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var sessao = await db.Sessoes.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == sessaoId && s.CampanhaId == campanhaId, cancelamento);
        if (sessao is null)
        {
            return TypedResults.NotFound();
        }

        if (sessao.Resumo is null)
        {
            return Conflito("Escreva o resumo e encerre a sessão antes de pedir propostas.");
        }

        // O limite de pendentes vale para a campanha inteira, venham da preparação ou do encerramento.
        var limiteDePendentes = opcoesDaPreparacao.Value.PropostasPendentes;
        var pendentes = await db.Propostas.AsNoTracking()
            .Where(p => p.CampanhaId == campanhaId && p.Situacao == SituacaoDaProposta.Pendente)
            .Select(p => new { p.Tipo, p.Nome, p.ElementoId })
            .ToListAsync(cancelamento);
        if (pendentes.Count >= limiteDePendentes)
        {
            return Conflito($"Já há {pendentes.Count} propostas pendentes. Aprove ou recuse algumas antes de pedir mais.");
        }

        var campanha = await db.Campanhas.AsNoTracking().SingleAsync(c => c.Id == campanhaId, cancelamento);
        // Projeção: a ficha nunca é lida (decisão 8 da fatia 7).
        var elementos = await db.ElementosDaHistoria.AsNoTracking()
            .Where(e => e.CampanhaId == campanhaId)
            .Select(e => new ElementoNoEncerramento(e.Id, e.Tipo, e.Nome, e.Situacao, e.Descricao, e.AtualizadoEm))
            .ToListAsync(cancelamento);
        var (presentes, ausentes) = await PresencaAsync(db, campanhaId, sessaoId, cancelamento);

        var limites = opcoes.Value;
        var montagem = InstrucoesDoEncerramento.Montar(
            new CampanhaParaEncerramento(campanha.Nome, campanha.HistoriaTroncal, elementos),
            new SessaoParaPropostas(sessao.Data, sessao.Plano, sessao.Resumo, presentes, ausentes),
            limites);
        string json;
        try
        {
            json = await modelo.GerarJsonAsync(
                montagem.Mensagens, InstrucoesDoEncerramento.Esquema(limites.PropostasPorPedido), limites.TokensDasPropostas, cancelamento);
        }
        catch (IaIndisponivelException e)
        {
            return ConsultaEndpoints.IaIndisponivel(e);
        }

        // Nomes de elementos e de propostas pendentes: pedir de novo não repete o mesmo elemento novo.
        var nomes = elementos.Select(e => e.Nome)
            .Concat(pendentes.Where(p => p.Nome != null).Select(p => p.Nome!))
            .ToList();
        var mudancasPendentes = pendentes
            .Where(p => p.ElementoId != null && p.Tipo is TipoDeProposta.MarcarComoOcorrido or TipoDeProposta.AcrescimoNoElemento)
            .Select(p => (p.Tipo, p.ElementoId!.Value))
            .ToList();
        var leitura = InstrucoesDoEncerramento.Ler(
            json,
            montagem.Numerados,
            nomes,
            mudancasPendentes,
            Math.Min(limites.PropostasPorPedido, limiteDePendentes - pendentes.Count));

        var agora = relogio.GetUtcNow();
        // Um milissegundo a mais para cada uma, como na preparação: o UUID v7 só ordena até o milissegundo.
        var novas = leitura.Propostas
            .Select((p, i) => Proposta.CriarDoEncerramento(
                campanhaId, sessaoId, p.Tipo, p.TipoDoElemento, p.Nome, p.Texto, p.ElementoId, agora.AddMilliseconds(i)))
            .ToList();
        db.Propostas.AddRange(novas);
        await db.SaveChangesAsync(cancelamento);

        var nomesDosElementos = elementos.ToDictionary(e => e.Id, e => e.Nome);
        return TypedResults.Ok(new PropostasDoEncerramento(
            novas.Select(p => PropostasEndpoints.Resposta(p, nomesDosElementos)).ToArray(),
            leitura.Descartadas,
            [.. montagem.Avisos]));
    }

    /// <summary>Nomes de quem esteve e de quem faltou, em ordem alfabética, como na Mesa.</summary>
    private static async Task<(List<string> Presentes, List<string> Ausentes)> PresencaAsync(
        AppDbContext db, Guid campanhaId, Guid sessaoId, CancellationToken cancelamento)
    {
        var personagens = await db.Personagens.AsNoTracking()
            .Where(p => p.CampanhaId == campanhaId)
            .Select(p => new { p.Id, p.Nome })
            .ToListAsync(cancelamento);
        var marcados = (await db.PresencasNasSessoes.AsNoTracking()
                .Where(p => p.SessaoId == sessaoId)
                .Select(p => p.PersonagemId)
                .ToListAsync(cancelamento))
            .ToHashSet();
        var ordem = StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);
        var nomes = personagens.OrderBy(p => p.Nome, ordem).ToList();
        return (
            nomes.Where(p => marcados.Contains(p.Id)).Select(p => p.Nome).ToList(),
            nomes.Where(p => !marcados.Contains(p.Id)).Select(p => p.Nome).ToList());
    }

    private static ProblemHttpResult Conflito(string mensagem) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: mensagem);
}
