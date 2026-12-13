using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Consulta;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.Features.RegrasDaCasa;
using AssistenteMestre.Api.Features.Sessoes;
using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Mesa;

public sealed record PedidoDaMesa(
    [property: Required(ErrorMessage = "Escreva o pedido.")]
    [property: MaxLength(MensagemDaConversa.TamanhoMaximoDoMestre, ErrorMessage = "Pedido longo demais.")]
    string Texto);

/// <summary>A sessão como a Mesa mostra: os nomes de quem está e de quem falta.</summary>
public sealed record SessaoNaMesa(Guid Id, DateOnly Data, string? Plano, string[] Presentes, string[] Ausentes);

/// <summary>
/// Um passo da Mesa: o pedido do mestre, as opções da IA (com <see cref="Opcoes"/>) ou o detalhe
/// de uma delas (com <see cref="DetalheDe"/> e <see cref="OpcaoDetalhada"/>).
/// </summary>
public sealed record MensagemDaMesa(
    Guid Id,
    PapelNaConversa Papel,
    string Texto,
    SituacaoDaMensagem Situacao,
    DateTimeOffset CriadaEm,
    OpcaoDaMesa[]? Opcoes,
    Guid? DetalheDe,
    int? OpcaoDetalhada);

public sealed record MesaResposta(SessaoNaMesa Sessao, MensagemDaMesa[] Mensagens);

/// <summary>O pedido e as opções, já guardados, e os cortes feitos no contexto.</summary>
public sealed record OpcoesGeradas(MensagemDaMesa Pedido, MensagemDaMesa Opcoes, string[] Avisos);

/// <summary>Último evento do detalhe: a resposta guardada.</summary>
public sealed record FimDoDetalhe(Guid MensagemId);

/// <summary>Eventos SSE do detalhe, na ordem: avisos (opcional), texto (vários) e, por último, fim ou erro.</summary>
public static class EventosDaMesa
{
    public const string Avisos = "avisos";
    public const string Texto = EventosDaConsulta.Texto;
    public const string Fim = EventosDaConsulta.Fim;
    public const string Erro = EventosDaConsulta.Erro;
}

/// <summary>
/// A Mesa de uma sessão (ADR 0016): opções curtas em JSON e o detalhe da escolhida em fluxo,
/// sem busca nos livros. Nada aqui altera a campanha (ADR 0012).
/// </summary>
public static partial class MesaEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static RouteGroupBuilder MapMesa(this RouteGroupBuilder api)
    {
        var mesa = api.MapGroup("/campanhas/{campanhaId:guid}/sessoes/{sessaoId:guid}/mesa")
            .WithTags("Mesa")
            .RequireAuthorization();

        mesa.MapGet("/", ObterAsync)
            .WithSummary("A sessão e os passos da Mesa: pedidos, opções e detalhes.");
        mesa.MapPost("/aquecer", AquecerAsync)
            .WithSummary("Carrega o modelo de texto na memória antes do primeiro pedido.");
        mesa.MapPost("/pedidos", PedirAsync)
            .WithSummary("Pede de 2 a 3 opções curtas à IA. Nada altera a campanha.");
        mesa.MapPost("/opcoes/{mensagemId:guid}/{indice:int}/detalhe", DetalharAsync)
            .WithSummary("Detalha uma das opções, por SSE. Nada altera a campanha.");

        return mesa;
    }

    private static async Task<Results<Ok<MesaResposta>, NotFound>> ObterAsync(
        Guid campanhaId, Guid sessaoId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        var sessao = await SessaoDoMestreAsync(db, principal, campanhaId, sessaoId, cancelamento);
        if (sessao is null)
        {
            return TypedResults.NotFound();
        }

        var (presentes, ausentes) = await PresencaAsync(db, campanhaId, sessaoId, cancelamento);
        var conversa = await ConversaDaMesaAsync(db, campanhaId, sessaoId, cancelamento);
        var mensagens = conversa is null
            ? []
            : await db.Mensagens.AsNoTracking()
                .Where(m => m.ConversaId == conversa.Id)
                .OrderBy(m => m.Id)
                .ToListAsync(cancelamento);
        return TypedResults.Ok(new MesaResposta(
            new SessaoNaMesa(sessao.Id, sessao.Data, sessao.Plano, [.. presentes], [.. ausentes]),
            mensagens.Select(Resposta).ToArray()));
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> AquecerAsync(
        Guid campanhaId,
        Guid sessaoId,
        ClaimsPrincipal principal,
        AppDbContext db,
        IModeloDeLinguagem modelo,
        IOptions<MesaOpcoes> opcoes,
        CancellationToken cancelamento)
    {
        if (await SessaoDoMestreAsync(db, principal, campanhaId, sessaoId, cancelamento) is null)
        {
            return TypedResults.NotFound();
        }

        try
        {
            await modelo.AquecerAsync(opcoes.Value.ManterCarregado, cancelamento);
        }
        catch (IaIndisponivelException e)
        {
            return ConsultaEndpoints.IaIndisponivel(e);
        }

        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<OpcoesGeradas>, NotFound, ProblemHttpResult>> PedirAsync(
        Guid campanhaId,
        Guid sessaoId,
        PedidoDaMesa requisicao,
        ClaimsPrincipal principal,
        AppDbContext db,
        IModeloDeLinguagem modelo,
        IOptions<MesaOpcoes> opcoes,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        var sessao = await SessaoDoMestreAsync(db, principal, campanhaId, sessaoId, cancelamento);
        if (sessao is null)
        {
            return TypedResults.NotFound();
        }

        var limites = opcoes.Value;
        var conversa = await ConversaDaMesaAsync(db, campanhaId, sessaoId, cancelamento, rastrear: true);
        if (conversa is not null && await db.Mensagens.CountAsync(m => m.ConversaId == conversa.Id, cancelamento) >= limites.MensagensPorMesa)
        {
            return Limite($"Limite de {limites.MensagensPorMesa} mensagens na Mesa desta sessão atingido.");
        }

        var texto = requisicao.Texto.Trim();
        var contexto = await ContextoAsync(db, principal.IdDoMestre(), campanhaId, sessao, cancelamento);
        var historico = conversa is null ? [] : await HistoricoAsync(db, conversa.Id, null, limites, cancelamento);
        var montagem = InstrucoesDaMesa.MontarOpcoes(texto, contexto.Campanha, contexto.Sessao, contexto.Regras, historico, limites);

        // A IA vem antes de guardar: se ela falhar ou não trouxer opções, nada fica na Mesa.
        string json;
        try
        {
            json = await modelo.GerarJsonAsync(
                montagem.Mensagens, InstrucoesDaMesa.Esquema(), limites.TokensDasOpcoes, cancelamento, limites.ManterCarregado);
        }
        catch (IaIndisponivelException e)
        {
            return ConsultaEndpoints.IaIndisponivel(e);
        }

        var lidas = InstrucoesDaMesa.LerOpcoes(json);
        if (lidas.Count == 0)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: "A IA não trouxe opções que deem para usar. Tente de novo, talvez com outras palavras.");
        }

        var agora = relogio.GetUtcNow();
        if (conversa is null)
        {
            conversa = Conversa.DaMesa(
                campanhaId, sessaoId, string.Create(CultureInfo.GetCultureInfo("pt-BR"), $"Mesa de {sessao.Data:dd/MM/yyyy}"), agora);
            db.Conversas.Add(conversa);
        }

        var pedido = MensagemDaConversa.DoMestre(conversa.Id, texto, agora);
        // Um milissegundo depois: o UUID v7 só ordena até o milissegundo (lição da fatia 5).
        var resposta = MensagensDaMesa.Opcoes(
            conversa.Id, InstrucoesDaMesa.ComoTexto(lidas), JsonSerializer.Serialize(lidas, Json), agora.AddMilliseconds(1));
        db.Mensagens.AddRange(pedido, resposta);
        conversa.Movimentar(agora);
        await db.SaveChangesAsync(cancelamento);

        return TypedResults.Ok(new OpcoesGeradas(Resposta(pedido), Resposta(resposta), [.. montagem.Avisos]));
    }

    private static async Task<Results<ServerSentEventsResult<object>, NotFound, ProblemHttpResult>> DetalharAsync(
        Guid campanhaId,
        Guid sessaoId,
        Guid mensagemId,
        int indice,
        ClaimsPrincipal principal,
        AppDbContext db,
        IModeloDeLinguagem modelo,
        IOptions<MesaOpcoes> opcoes,
        TimeProvider relogio,
        ILoggerFactory logs,
        CancellationToken cancelamento)
    {
        var sessao = await SessaoDoMestreAsync(db, principal, campanhaId, sessaoId, cancelamento);
        var conversa = sessao is null ? null : await ConversaDaMesaAsync(db, campanhaId, sessaoId, cancelamento, rastrear: true);
        if (conversa is null)
        {
            return TypedResults.NotFound();
        }

        // As opções precisam ser desta Mesa; o pedido é a mensagem do mestre logo antes delas.
        var mensagemDasOpcoes = await db.Mensagens.AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == mensagemId && m.ConversaId == conversa.Id && m.Opcoes != null, cancelamento);
        var lidas = mensagemDasOpcoes is null ? [] : LerGuardadas(mensagemDasOpcoes.Opcoes!);
        if (indice < 0 || indice >= lidas.Length)
        {
            return TypedResults.NotFound();
        }

        var limites = opcoes.Value;
        if (await db.Mensagens.CountAsync(m => m.ConversaId == conversa.Id, cancelamento) >= limites.MensagensPorMesa)
        {
            return Limite($"Limite de {limites.MensagensPorMesa} mensagens na Mesa desta sessão atingido.");
        }

        var pedido = await db.Mensagens.AsNoTracking()
            .Where(m => m.ConversaId == conversa.Id && m.Id < mensagemId && m.Papel == PapelNaConversa.Mestre)
            .OrderByDescending(m => m.Id)
            .FirstAsync(cancelamento);
        var contexto = await ContextoAsync(db, principal.IdDoMestre(), campanhaId, sessao!, cancelamento);
        var historico = await HistoricoAsync(db, conversa.Id, pedido.Id, limites, cancelamento);
        var montagem = InstrucoesDaMesa.MontarDetalhe(
            pedido.Texto, lidas[indice], contexto.Campanha, contexto.Sessao, contexto.Regras, historico, limites);

        var detalhe = new ContextoDoDetalhe(
            db, relogio, conversa, mensagemId, indice, limites, logs.CreateLogger(typeof(MesaEndpoints)));
        return TypedResults.ServerSentEvents(Eventos(detalhe, montagem, modelo, cancelamento));
    }

    private sealed record ContextoDoDetalhe(
        AppDbContext Db, TimeProvider Relogio, Conversa Conversa, Guid OpcoesId, int Indice, MesaOpcoes Limites, ILogger Log);

    private static async IAsyncEnumerable<SseItem<object>> Eventos(
        ContextoDoDetalhe contexto,
        MontagemDaMesa montagem,
        IModeloDeLinguagem modelo,
        [EnumeratorCancellation] CancellationToken cancelamento)
    {
        if (montagem.Avisos.Count > 0)
        {
            yield return new SseItem<object>(montagem.Avisos, EventosDaMesa.Avisos);
        }

        var ajustes = new AjustesDaChamada(contexto.Limites.TokensDoDetalhe, contexto.Limites.ManterCarregado);
        var resposta = new StringBuilder();
        string? falha = null;
        MensagemDaConversa? guardada = null;
        try
        {
            await using var pedacos = modelo.ResponderAsync(montagem.Mensagens, cancelamento, ajustes).GetAsyncEnumerator(cancelamento);
            while (true)
            {
                // O C# não permite yield dentro de um try com catch: o erro é guardado e enviado depois.
                try
                {
                    if (!await pedacos.MoveNextAsync())
                    {
                        break;
                    }
                }
                catch (IaIndisponivelException e)
                {
                    falha = e.Message;
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    LogFalhaNoDetalhe(contexto.Log, e);
                    falha = "A IA local parou de responder no meio. Tente de novo.";
                }

                if (falha is not null)
                {
                    break;
                }

                resposta.Append(pedacos.Current);
                yield return new SseItem<object>(pedacos.Current, EventosDaMesa.Texto);
            }

            guardada = await GuardarAsync(
                contexto, resposta.ToString(), falha is null ? SituacaoDaMensagem.Completa : SituacaoDaMensagem.Falhou);
        }
        finally
        {
            // O mestre parou ou saiu da tela: o que já chegou fica guardado como interrompido.
            if (guardada is null && falha is null)
            {
                await GuardarAsync(contexto, resposta.ToString(), SituacaoDaMensagem.Interrompida);
            }
        }

        if (falha is not null)
        {
            yield return new SseItem<object>(new ErroDaResposta(falha), EventosDaMesa.Erro);
            yield break;
        }

        yield return new SseItem<object>(new FimDoDetalhe(guardada!.Id), EventosDaMesa.Fim);
    }

    /// <summary>
    /// Sem o cancelamento do pedido, como na preparação: o que chegou fica mesmo quando o mestre
    /// sai da tela. Interrompido ou com falha sem nenhum texto não é guardado.
    /// </summary>
    private static async Task<MensagemDaConversa?> GuardarAsync(ContextoDoDetalhe contexto, string texto, SituacaoDaMensagem situacao)
    {
        if (texto.Length == 0 && situacao != SituacaoDaMensagem.Completa)
        {
            return null;
        }

        var agora = contexto.Relogio.GetUtcNow();
        var mensagem = MensagensDaMesa.Detalhe(contexto.Conversa.Id, contexto.OpcoesId, contexto.Indice, texto, situacao, agora);
        contexto.Db.Mensagens.Add(mensagem);
        contexto.Conversa.Movimentar(agora);
        await contexto.Db.SaveChangesAsync(CancellationToken.None);
        return mensagem;
    }

    // Só o tipo do erro: o texto da campanha nunca vai para o log.
    [LoggerMessage(Level = LogLevel.Error, Message = "O detalhe da IA falhou no meio, na Mesa.")]
    private static partial void LogFalhaNoDetalhe(ILogger log, Exception erro);

    private sealed record ContextoDaMesa(CampanhaDaMesa Campanha, SessaoDaMesa Sessao, string[] Regras);

    private static async Task<ContextoDaMesa> ContextoAsync(
        AppDbContext db, Guid mestreId, Guid campanhaId, Sessao sessao, CancellationToken cancelamento)
    {
        var campanha = await db.Campanhas.AsNoTracking().SingleAsync(c => c.Id == campanhaId, cancelamento);
        var elementos = await db.ElementosDaHistoria.AsNoTracking()
            .Where(e => e.CampanhaId == campanhaId)
            .Select(e => new ElementoParaIa(e.Tipo, e.Nome, e.Situacao, e.Descricao, e.AtualizadoEm))
            .ToListAsync(cancelamento);
        var (presentes, ausentes) = await PresencaAsync(db, campanhaId, sessao.Id, cancelamento);
        var regras = (await RegrasDaCasaEndpoints.AplicaveisAsync(db, mestreId, campanhaId, cancelamento))
            .Select(r => r.Texto)
            .ToArray();
        var ultima = await SessoesEndpoints.UltimaEncerradaAsync(db, campanhaId, cancelamento, antesDe: sessao);
        return new(
            new CampanhaDaMesa(
                campanha.Nome, campanha.Sistema, campanha.Edicao, campanha.Ambientacao, campanha.HistoriaTroncal, elementos, ultima),
            new SessaoDaMesa(sessao.Data, sessao.Plano, presentes, ausentes),
            regras);
    }

    /// <summary>Nomes dos personagens da campanha, na ordem de cadastro, separados pela presença na sessão.</summary>
    private static async Task<(List<string> Presentes, List<string> Ausentes)> PresencaAsync(
        AppDbContext db, Guid campanhaId, Guid sessaoId, CancellationToken cancelamento)
    {
        var personagens = await db.Personagens.AsNoTracking()
            .Where(p => p.CampanhaId == campanhaId)
            .OrderBy(p => p.CriadoEm)
            .Select(p => new { p.Nome, Presente = db.PresencasNasSessoes.Any(s => s.SessaoId == sessaoId && s.PersonagemId == p.Id) })
            .ToListAsync(cancelamento);
        return (
            personagens.Where(p => p.Presente).Select(p => p.Nome).ToList(),
            personagens.Where(p => !p.Presente).Select(p => p.Nome).ToList());
    }

    /// <summary>Passos anteriores (opcionalmente só os de antes de uma mensagem), sem os que falharam.</summary>
    private static async Task<List<MensagemAnterior>> HistoricoAsync(
        AppDbContext db, Guid conversaId, Guid? antesDe, MesaOpcoes limites, CancellationToken cancelamento) =>
        (await db.Mensagens.AsNoTracking()
            .Where(m => m.ConversaId == conversaId && m.Situacao != SituacaoDaMensagem.Falhou && (antesDe == null || m.Id < antesDe))
            .OrderByDescending(m => m.Id)
            .Take(limites.PassosDoHistorico)
            .Select(m => new MensagemAnterior(m.Papel, m.Texto))
            .ToListAsync(cancelamento))
        .AsEnumerable()
        .Reverse()
        .ToList();

    /// <summary>A campanha é do mestre (regra 1) e a sessão é desta campanha.</summary>
    private static async Task<Sessao?> SessaoDoMestreAsync(
        AppDbContext db, ClaimsPrincipal principal, Guid campanhaId, Guid sessaoId, CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return null;
        }

        return await db.Sessoes.AsNoTracking().SingleOrDefaultAsync(s => s.Id == sessaoId && s.CampanhaId == campanhaId, cancelamento);
    }

    private static Task<Conversa?> ConversaDaMesaAsync(
        AppDbContext db, Guid campanhaId, Guid sessaoId, CancellationToken cancelamento, bool rastrear = false) =>
        (rastrear ? db.Conversas : db.Conversas.AsNoTracking())
            .SingleOrDefaultAsync(c => c.SessaoId == sessaoId && c.CampanhaId == campanhaId && c.Modo == ModoDaConversa.Mesa, cancelamento);

    private static OpcaoDaMesa[] LerGuardadas(string json) => JsonSerializer.Deserialize<OpcaoDaMesa[]>(json, Json) ?? [];

    private static MensagemDaMesa Resposta(MensagemDaConversa m) =>
        new(m.Id, m.Papel, m.Texto, m.Situacao, m.CriadaEm, m.Opcoes is null ? null : LerGuardadas(m.Opcoes), m.DetalheDe, m.OpcaoDetalhada);

    private static ProblemHttpResult Limite(string mensagem) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: mensagem);
}
