using System.ComponentModel.DataAnnotations;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text;
using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Features.RegrasDaCasa;
using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AssistenteMestre.Api.Features.Consulta;

public sealed record PerguntaRequisicao(
    [property: Required(ErrorMessage = "Escreva a pergunta.")]
    [property: MaxLength(PerguntaRequisicao.TamanhoMaximo, ErrorMessage = "Pergunta longa demais.")]
    string Pergunta,
    Guid? CampanhaId = null)
{
    public const int TamanhoMaximo = 1000;
}

/// <summary>Fonte numerada como foi enviada à IA. Livro e página vêm do banco (ADR 0013).</summary>
/// <param name="LidaPorOcr">A página foi lida por OCR e pode ter erros (ADR 0018).</param>
public sealed record FonteDaResposta(
    int Numero, Guid LivroId, string Livro, int Pagina, string? PaginaImpressa, string Texto, bool LidaPorOcr);

/// <summary>Último evento: os números das fontes que a IA citou, já conferidos.</summary>
public sealed record FimDaResposta(int[] Citadas);

public sealed record ErroDaResposta(string Mensagem);

/// <summary>
/// Nomes dos eventos SSE, na ordem em que chegam: fontes, regras (opcional), aviso
/// (opcional), texto (vários) e, por último, fim ou erro.
/// </summary>
public static class EventosDaConsulta
{
    public const string Fontes = "fontes";
    public const string Regras = "regras";
    public const string Aviso = "aviso";
    public const string Texto = "texto";
    public const string Fim = "fim";
    public const string Erro = "erro";
}

public static partial class ConsultaEndpoints
{
    public const string SemFontes = "Não encontrei nada sobre isso nos seus livros.";

    public static RouteGroupBuilder MapConsulta(this RouteGroupBuilder api)
    {
        var consulta = api.MapGroup("/consulta").WithTags("Consulta").RequireAuthorization();

        // Só a busca, sem a IA escrever: serve para medir a busca com o gabarito do autor
        // e para conferir os trechos sem esperar uma resposta.
        consulta.MapPost("/trechos", BuscarTrechosAsync)
            .WithSummary("Trechos dos livros do mestre mais relacionados à pergunta (busca híbrida).");

        consulta.MapPost("/resposta", ResponderAsync)
            .WithSummary("Responde com base nos livros do mestre, por SSE: fontes, texto aos pedaços e fim.");

        return consulta;
    }

    private static async Task<Results<ServerSentEventsResult<object>, ProblemHttpResult>> ResponderAsync(
        PerguntaRequisicao requisicao,
        ClaimsPrincipal principal,
        BuscaHibrida busca,
        AppDbContext db,
        IGeradorDeVetores vetores,
        IModeloDeLinguagem modelo,
        ILoggerFactory logs,
        CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        var pergunta = requisicao.Pergunta.Trim();
        var campanhaId = requisicao.CampanhaId;
        if (!await CampanhaDoMestreAsync(db, mestreId, campanhaId, cancelamento))
        {
            return CampanhaNaoEncontrada();
        }

        // A busca vem antes do fluxo: se a IA estiver desligada, a resposta ainda pode ser
        // um 503 comum, que o cliente trata como qualquer erro.
        IReadOnlyList<TrechoEncontrado> trechos;
        try
        {
            trechos = await busca.BuscarAsync(mestreId, campanhaId, pergunta, cancelamento);
        }
        catch (IaIndisponivelException e)
        {
            return IaIndisponivel(e);
        }

        var aviso = await AvisoDosLivrosAsync(db, mestreId, campanhaId, vetores.Modelo, cancelamento);

        // As da biblioteca sempre; as da campanha só com ela escolhida (regra 7 do domínio).
        var regras = (await RegrasDaCasaEndpoints.AplicaveisAsync(db, mestreId, campanhaId, cancelamento))
            .Select(r => new RegraDaCasaResposta(r.Id, r.Texto, r.CampanhaId))
            .ToArray();

        var log = logs.CreateLogger(typeof(ConsultaEndpoints));
        return TypedResults.ServerSentEvents(Eventos(pergunta, trechos, regras, aviso, modelo, log, cancelamento));
    }

    private static async IAsyncEnumerable<SseItem<object>> Eventos(
        string pergunta,
        IReadOnlyList<TrechoEncontrado> trechos,
        RegraDaCasaResposta[] regras,
        string? aviso,
        IModeloDeLinguagem modelo,
        ILogger log,
        [EnumeratorCancellation] CancellationToken cancelamento)
    {
        // As fontes saem antes da IA começar: o mestre já pode ler as páginas enquanto espera.
        var fontes = trechos
            .Select((t, i) => new FonteDaResposta(i + 1, t.LivroId, t.Livro, t.Pagina, t.PaginaImpressa, t.Texto, t.LidaPorOcr))
            .ToArray();
        yield return new SseItem<object>(fontes, EventosDaConsulta.Fontes);

        // Mostradas à parte, como as fontes: o mestre vê quais regras dele valeram.
        if (regras.Length > 0)
        {
            yield return new SseItem<object>(regras, EventosDaConsulta.Regras);
        }

        if (aviso is not null)
        {
            yield return new SseItem<object>(aviso, EventosDaConsulta.Aviso);
        }

        if (trechos.Count == 0)
        {
            // Sem fonte não há o que interpretar: a IA nem é chamada (ADR 0013).
            yield return new SseItem<object>(SemFontes, EventosDaConsulta.Texto);
            yield return new SseItem<object>(new FimDaResposta([]), EventosDaConsulta.Fim);
            yield break;
        }

        var resposta = new StringBuilder();
        await using var pedacos = modelo
            .ResponderAsync(InstrucoesDeConsulta.Montar(pergunta, trechos, regras.Select(r => r.Texto).ToArray()), cancelamento)
            .GetAsyncEnumerator(cancelamento);
        while (true)
        {
            // O C# não permite yield dentro de um try com catch: o erro é guardado e enviado depois.
            string? mensagemDeErro = null;
            try
            {
                if (!await pedacos.MoveNextAsync())
                {
                    break;
                }
            }
            catch (IaIndisponivelException e)
            {
                mensagemDeErro = e.Message;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                LogFalhaNaResposta(log, e);
                mensagemDeErro = "A IA local parou de responder no meio. Tente de novo.";
            }

            if (mensagemDeErro is not null)
            {
                yield return new SseItem<object>(new ErroDaResposta(mensagemDeErro), EventosDaConsulta.Erro);
                yield break;
            }

            resposta.Append(pedacos.Current);
            yield return new SseItem<object>(pedacos.Current, EventosDaConsulta.Texto);
        }

        yield return new SseItem<object>(
            new FimDaResposta(LeitorDeCitacoes.Ler(resposta.ToString(), trechos.Count)),
            EventosDaConsulta.Fim);
    }

    // Só o tipo do erro: a pergunta e o texto dos livros nunca vão para o log.
    [LoggerMessage(Level = LogLevel.Error, Message = "A resposta da IA falhou no meio.")]
    private static partial void LogFalhaNaResposta(ILogger log, Exception erro);

    private static async Task<Results<Ok<TrechoEncontrado[]>, ProblemHttpResult>> BuscarTrechosAsync(
        PerguntaRequisicao requisicao,
        ClaimsPrincipal principal,
        BuscaHibrida busca,
        AppDbContext db,
        CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        if (!await CampanhaDoMestreAsync(db, mestreId, requisicao.CampanhaId, cancelamento))
        {
            return CampanhaNaoEncontrada();
        }

        try
        {
            var trechos = await busca.BuscarAsync(mestreId, requisicao.CampanhaId, requisicao.Pergunta.Trim(), cancelamento);
            return TypedResults.Ok(trechos.ToArray());
        }
        catch (IaIndisponivelException e)
        {
            return IaIndisponivel(e);
        }
    }

    /// <summary>
    /// Avisa quando a campanha não tem livros ou quando algum livro ainda está em preparação
    /// (a busca pode estar incompleta). Usado também pela conversa de preparação.
    /// </summary>
    internal static async Task<string?> AvisoDosLivrosAsync(
        AppDbContext db, Guid mestreId, Guid? campanhaId, string modeloDosVetores, CancellationToken cancelamento)
    {
        if (campanhaId is not null && !await db.LivrosDasCampanhas.AnyAsync(v => v.CampanhaId == campanhaId, cancelamento))
        {
            return "Esta campanha ainda não tem livros escolhidos.";
        }

        var emPreparo = await db.Livros.CountAsync(
            l => l.MestreId == mestreId
                && l.Situacao != SituacaoLivro.Falhou
                && l.ErroDaIndexacao == null
                && !(l.Situacao == SituacaoLivro.Concluido && l.IndexadoEm != null && l.ModeloDosVetores == modeloDosVetores)
                && (campanhaId == null || db.LivrosDasCampanhas.Any(v => v.CampanhaId == campanhaId && v.LivroId == l.Id)),
            cancelamento);
        return emPreparo > 0 ? $"{emPreparo} livro(s) ainda em preparação: a busca pode estar incompleta." : null;
    }

    /// <summary>Sem campanha, vale a biblioteca inteira. Campanha de outro mestre é tratada como inexistente.</summary>
    private static async Task<bool> CampanhaDoMestreAsync(
        AppDbContext db, Guid mestreId, Guid? campanhaId, CancellationToken cancelamento) =>
        campanhaId is null || await db.Campanhas.AnyAsync(c => c.Id == campanhaId && c.MestreId == mestreId, cancelamento);

    private static ProblemHttpResult CampanhaNaoEncontrada() =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Campanha não encontrada.");

    internal static ProblemHttpResult IaIndisponivel(IaIndisponivelException e) =>
        TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: e.Message);
}
