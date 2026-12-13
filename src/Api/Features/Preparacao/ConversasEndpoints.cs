using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Consulta;
using AssistenteMestre.Api.Features.RegrasDaCasa;
using AssistenteMestre.Api.Features.Sessoes;
using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Preparacao;

public sealed record NovaConversa(
    [property: MaxLength(Conversa.TamanhoMaximoTitulo, ErrorMessage = "Título longo demais.")] string? Titulo);

public sealed record TituloDaConversa(
    [property: Required(ErrorMessage = "Informe o título.")]
    [property: MaxLength(Conversa.TamanhoMaximoTitulo, ErrorMessage = "Título longo demais.")]
    string Titulo);

public sealed record MensagemRequisicao(
    [property: Required(ErrorMessage = "Escreva a mensagem.")]
    [property: MaxLength(MensagemDaConversa.TamanhoMaximoDoMestre, ErrorMessage = "Mensagem longa demais.")]
    string Texto);

public sealed record ConversaResumo(Guid Id, string Titulo, DateTimeOffset AtualizadaEm, int Mensagens);

/// <summary>Fonte guardada. Sem o livro (excluído), ficam título e página, sem o texto (regra 12).</summary>
/// <param name="LidaPorOcr">A página, como está hoje no livro, foi lida por OCR (ADR 0018).</param>
public sealed record FonteGuardada(
    int Numero, Guid? LivroId, string Livro, int Pagina, string? PaginaImpressa, string? Texto, bool Citada, bool LidaPorOcr);

public sealed record MensagemResposta(
    Guid Id, PapelNaConversa Papel, string Texto, SituacaoDaMensagem Situacao, DateTimeOffset CriadaEm, FonteGuardada[] Fontes);

public sealed record ConversaResposta(Guid Id, string Titulo, DateTimeOffset AtualizadaEm, MensagemResposta[] Mensagens);

/// <summary>Último evento: a resposta guardada, com as fontes citadas já conferidas.</summary>
public sealed record FimDaMensagem(Guid MensagemId, int[] Citadas);

/// <summary>
/// Nomes dos eventos SSE, na ordem em que chegam: mestre (a mensagem guardada), fontes,
/// regras (opcional), avisos (opcional), texto (vários) e, por último, fim ou erro.
/// </summary>
public static class EventosDaConversa
{
    public const string Mestre = "mestre";
    public const string Fontes = EventosDaConsulta.Fontes;
    public const string Regras = EventosDaConsulta.Regras;
    public const string Avisos = "avisos";
    public const string Texto = EventosDaConsulta.Texto;
    public const string Fim = EventosDaConsulta.Fim;
    public const string Erro = EventosDaConsulta.Erro;
}

public static partial class ConversasEndpoints
{
    public static RouteGroupBuilder MapConversas(this RouteGroupBuilder api)
    {
        var conversas = api.MapGroup("/campanhas/{campanhaId:guid}/conversas")
            .WithTags("Preparação")
            .RequireAuthorization();

        conversas.MapGet("/", ListarAsync)
            .WithSummary("Conversas de preparação da campanha, das mais recentes para as mais antigas.");
        conversas.MapPost("/", CriarAsync)
            .WithSummary("Começa uma conversa de preparação.");
        conversas.MapGet("/{conversaId:guid}", ObterAsync)
            .WithSummary("A conversa com as mensagens e as fontes de cada resposta.");
        conversas.MapPut("/{conversaId:guid}", RenomearAsync)
            .WithSummary("Troca o título da conversa.");
        conversas.MapDelete("/{conversaId:guid}", ExcluirAsync)
            .WithSummary("Exclui a conversa e as mensagens dela.");
        conversas.MapPost("/{conversaId:guid}/mensagens", EnviarAsync)
            .WithSummary("Envia uma mensagem e recebe a resposta da IA por SSE. Nada altera a campanha.");

        return conversas;
    }

    private static async Task<Results<Ok<ConversaResumo[]>, NotFound>> ListarAsync(
        Guid campanhaId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var conversas = await db.Conversas.AsNoTracking()
            .Where(c => c.CampanhaId == campanhaId && c.Modo == ModoDaConversa.Preparacao)
            .OrderByDescending(c => c.AtualizadaEm)
            .Select(c => new ConversaResumo(c.Id, c.Titulo, c.AtualizadaEm, db.Mensagens.Count(m => m.ConversaId == c.Id)))
            .ToArrayAsync(cancelamento);
        return TypedResults.Ok(conversas);
    }

    private static async Task<Results<Created<ConversaResumo>, NotFound, ProblemHttpResult>> CriarAsync(
        Guid campanhaId,
        NovaConversa requisicao,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider relogio,
        IOptions<PreparacaoOpcoes> opcoes,
        CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var limite = opcoes.Value.ConversasPorCampanha;
        if (await db.Conversas.CountAsync(c => c.CampanhaId == campanhaId && c.Modo == ModoDaConversa.Preparacao, cancelamento) >= limite)
        {
            return Limite($"Limite de {limite} conversas por campanha atingido. Exclua alguma antiga.");
        }

        var agora = relogio.GetUtcNow();
        var titulo = string.IsNullOrWhiteSpace(requisicao.Titulo)
            ? string.Create(CultureInfo.GetCultureInfo("pt-BR"), $"Conversa de {agora:dd/MM/yyyy}")
            : requisicao.Titulo;
        var conversa = Conversa.Criar(campanhaId, titulo, agora);
        db.Conversas.Add(conversa);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Created(
            $"/api/campanhas/{campanhaId}/conversas/{conversa.Id}",
            new ConversaResumo(conversa.Id, conversa.Titulo, conversa.AtualizadaEm, 0));
    }

    private static async Task<Results<Ok<ConversaResposta>, NotFound>> ObterAsync(
        Guid campanhaId, Guid conversaId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        var conversa = await ConversaDoMestreAsync(db, principal, campanhaId, conversaId, cancelamento);
        if (conversa is null)
        {
            return TypedResults.NotFound();
        }

        var mensagens = await db.Mensagens.AsNoTracking()
            .Where(m => m.ConversaId == conversaId)
            .OrderBy(m => m.Id)
            .ToListAsync(cancelamento);
        var ids = mensagens.Select(m => m.Id).ToList();
        var fontes = await db.FontesDasMensagens.AsNoTracking()
            .Where(f => ids.Contains(f.MensagemId))
            .OrderBy(f => f.Numero)
            .ToListAsync(cancelamento);

        // O texto vem do trecho enquanto o livro existir. Sem o livro, a citação fica sem texto.
        var livros = fontes.Where(f => f.LivroId != null).Select(f => f.LivroId!.Value).Distinct().ToList();
        var paginas = fontes.Select(f => f.Pagina).Distinct().ToList();
        var trechos = await db.Trechos.AsNoTracking()
            .Where(t => livros.Contains(t.LivroId) && paginas.Contains(t.Pagina))
            .Select(t => new { t.LivroId, t.Pagina, t.Ordem, t.Texto })
            .ToListAsync(cancelamento);
        var textos = trechos.ToDictionary(t => (t.LivroId, t.Pagina, t.Ordem), t => t.Texto);
        // Como o texto, a origem vem da página atual: um livro lido de novo por OCR muda a marca.
        var lidasPorOcr = (await db.Paginas.AsNoTracking()
                .Where(p => livros.Contains(p.LivroId) && paginas.Contains(p.Numero) && p.LidaPorOcr)
                .Select(p => new { p.LivroId, p.Numero })
                .ToListAsync(cancelamento))
            .Select(p => (p.LivroId, p.Numero))
            .ToHashSet();

        var porMensagem = fontes.ToLookup(f => f.MensagemId);
        return TypedResults.Ok(new ConversaResposta(
            conversa.Id,
            conversa.Titulo,
            conversa.AtualizadaEm,
            mensagens.Select(m => new MensagemResposta(
                m.Id,
                m.Papel,
                m.Texto,
                m.Situacao,
                m.CriadaEm,
                porMensagem[m.Id].Select(f => new FonteGuardada(
                    f.Numero,
                    f.LivroId,
                    f.Livro,
                    f.Pagina,
                    f.PaginaImpressa,
                    f.LivroId is { } livroId ? textos.GetValueOrDefault((livroId, f.Pagina, f.Ordem)) : null,
                    f.Citada,
                    f.LivroId is { } livro && lidasPorOcr.Contains((livro, f.Pagina)))).ToArray())).ToArray()));
    }

    private static async Task<Results<NoContent, NotFound>> RenomearAsync(
        Guid campanhaId,
        Guid conversaId,
        TituloDaConversa requisicao,
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken cancelamento)
    {
        var conversa = await ConversaDoMestreAsync(db, principal, campanhaId, conversaId, cancelamento, rastrear: true);
        if (conversa is null)
        {
            return TypedResults.NotFound();
        }

        conversa.Renomear(requisicao.Titulo);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> ExcluirAsync(
        Guid campanhaId, Guid conversaId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        // Mensagens e fontes saem junto (cascade no banco).
        var excluidas = await db.Conversas
            .Where(c => c.Id == conversaId && c.CampanhaId == campanhaId && c.Modo == ModoDaConversa.Preparacao)
            .ExecuteDeleteAsync(cancelamento);
        return excluidas == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Results<ServerSentEventsResult<object>, NotFound, ProblemHttpResult>> EnviarAsync(
        Guid campanhaId,
        Guid conversaId,
        MensagemRequisicao requisicao,
        ClaimsPrincipal principal,
        AppDbContext db,
        BuscaHibrida busca,
        IGeradorDeVetores vetores,
        IModeloDeLinguagem modelo,
        IOptions<PreparacaoOpcoes> opcoes,
        TimeProvider relogio,
        ILoggerFactory logs,
        CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        var conversa = await ConversaDoMestreAsync(db, principal, campanhaId, conversaId, cancelamento, rastrear: true);
        if (conversa is null)
        {
            return TypedResults.NotFound();
        }

        var limites = opcoes.Value;
        if (await db.Mensagens.CountAsync(m => m.ConversaId == conversaId, cancelamento) >= limites.MensagensPorConversa)
        {
            return Limite($"Limite de {limites.MensagensPorConversa} mensagens por conversa atingido. Comece outra conversa.");
        }

        // A busca vem antes do fluxo e antes de guardar: com a IA desligada, a resposta é um
        // 503 comum e a mensagem não fica órfã na conversa.
        var texto = requisicao.Texto.Trim();
        IReadOnlyList<TrechoEncontrado> trechos;
        try
        {
            trechos = await busca.BuscarAsync(mestreId, campanhaId, texto, cancelamento, limites.TrechosPorMensagem);
        }
        catch (IaIndisponivelException e)
        {
            return ConsultaEndpoints.IaIndisponivel(e);
        }

        var campanha = await CampanhaParaIaAsync(db, campanhaId, cancelamento);
        var regras = (await RegrasDaCasaEndpoints.AplicaveisAsync(db, mestreId, campanhaId, cancelamento))
            .Select(r => new RegraDaCasaResposta(r.Id, r.Texto, r.CampanhaId))
            .ToArray();

        // Só as mais recentes podem caber no orçamento; as que falharam não entram no histórico.
        var historico = (await db.Mensagens.AsNoTracking()
                .Where(m => m.ConversaId == conversaId && m.Situacao != SituacaoDaMensagem.Falhou)
                .OrderByDescending(m => m.Id)
                .Take(limites.MensagensDoHistorico * 2)
                .Select(m => new MensagemAnterior(m.Papel, m.Texto))
                .ToListAsync(cancelamento))
            .AsEnumerable()
            .Reverse()
            .ToList();

        var montagem = InstrucoesDePreparacao.Montar(
            texto, campanha, regras.Select(r => r.Texto).ToArray(), trechos, historico, limites);
        var avisos = new List<string>();
        if (await ConsultaEndpoints.AvisoDosLivrosAsync(db, mestreId, campanhaId, vetores.Modelo, cancelamento) is { } avisoDosLivros)
        {
            avisos.Add(avisoDosLivros);
        }

        avisos.AddRange(montagem.Avisos);

        var agora = relogio.GetUtcNow();
        var doMestre = MensagemDaConversa.DoMestre(conversaId, texto, agora);
        db.Mensagens.Add(doMestre);
        conversa.Movimentar(agora);
        await db.SaveChangesAsync(cancelamento);

        var contexto = new ContextoDaResposta(db, relogio, conversa, trechos, logs.CreateLogger(typeof(ConversasEndpoints)));
        return TypedResults.ServerSentEvents(
            Eventos(contexto, Resposta(doMestre, []), regras, avisos, montagem.Mensagens, modelo, cancelamento));
    }

    private sealed record ContextoDaResposta(
        AppDbContext Db, TimeProvider Relogio, Conversa Conversa, IReadOnlyList<TrechoEncontrado> Trechos, ILogger Log);

    private static async IAsyncEnumerable<SseItem<object>> Eventos(
        ContextoDaResposta contexto,
        MensagemResposta doMestre,
        RegraDaCasaResposta[] regras,
        List<string> avisos,
        IReadOnlyList<MensagemDoChat> mensagens,
        IModeloDeLinguagem modelo,
        [EnumeratorCancellation] CancellationToken cancelamento)
    {
        yield return new SseItem<object>(doMestre, EventosDaConversa.Mestre);

        // As fontes saem antes da IA começar, como na consulta (ADR 0013).
        var trechos = contexto.Trechos;
        var fontes = trechos
            .Select((t, i) => new FonteDaResposta(i + 1, t.LivroId, t.Livro, t.Pagina, t.PaginaImpressa, t.Texto, t.LidaPorOcr))
            .ToArray();
        yield return new SseItem<object>(fontes, EventosDaConversa.Fontes);

        if (regras.Length > 0)
        {
            yield return new SseItem<object>(regras, EventosDaConversa.Regras);
        }

        if (avisos.Count > 0)
        {
            yield return new SseItem<object>(avisos, EventosDaConversa.Avisos);
        }

        // Em criação, a IA responde mesmo sem trechos: a resposta fica só como sugestão (ADR 0013).
        var resposta = new StringBuilder();
        string? falha = null;
        MensagemDaConversa? guardada = null;
        try
        {
            await using var pedacos = modelo.ResponderAsync(mensagens, cancelamento).GetAsyncEnumerator(cancelamento);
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
                    LogFalhaNaResposta(contexto.Log, e);
                    falha = "A IA local parou de responder no meio. Tente de novo.";
                }

                if (falha is not null)
                {
                    break;
                }

                resposta.Append(pedacos.Current);
                yield return new SseItem<object>(pedacos.Current, EventosDaConversa.Texto);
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
            yield return new SseItem<object>(new ErroDaResposta(falha), EventosDaConversa.Erro);
            yield break;
        }

        yield return new SseItem<object>(
            new FimDaMensagem(guardada!.Id, LeitorDeCitacoes.Ler(guardada.Texto, trechos.Count)),
            EventosDaConversa.Fim);
    }

    /// <summary>
    /// Guarda a resposta e as fontes. Sem o cancelamento do pedido: quando o mestre sai da tela
    /// no meio, o pedido já foi cancelado, e mesmo assim o que chegou deve ficar. Uma resposta
    /// interrompida ou com falha sem nenhum texto não é guardada.
    /// </summary>
    private static async Task<MensagemDaConversa?> GuardarAsync(ContextoDaResposta contexto, string texto, SituacaoDaMensagem situacao)
    {
        if (texto.Length == 0 && situacao != SituacaoDaMensagem.Completa)
        {
            return null;
        }

        var agora = contexto.Relogio.GetUtcNow();
        var mensagem = MensagemDaConversa.DoAssistente(contexto.Conversa.Id, texto, situacao, agora);
        var citadas = LeitorDeCitacoes.Ler(mensagem.Texto, contexto.Trechos.Count);
        contexto.Db.Mensagens.Add(mensagem);
        contexto.Db.FontesDasMensagens.AddRange(contexto.Trechos.Select((t, i) => new FonteDaMensagem(
            mensagem.Id, i + 1, t.LivroId, t.Livro, t.Pagina, t.PaginaImpressa, t.Ordem, citadas.Contains(i + 1))));
        contexto.Conversa.Movimentar(agora);
        await contexto.Db.SaveChangesAsync(CancellationToken.None);
        return mensagem;
    }

    // Só o tipo do erro: a mensagem e o texto dos livros nunca vão para o log.
    [LoggerMessage(Level = LogLevel.Error, Message = "A resposta da IA falhou no meio de uma conversa de preparação.")]
    private static partial void LogFalhaNaResposta(ILogger log, Exception erro);

    private static async Task<CampanhaParaIa> CampanhaParaIaAsync(AppDbContext db, Guid campanhaId, CancellationToken cancelamento)
    {
        var campanha = await db.Campanhas.AsNoTracking().SingleAsync(c => c.Id == campanhaId, cancelamento);
        var elementos = await db.ElementosDaHistoria.AsNoTracking()
            .Where(e => e.CampanhaId == campanhaId)
            .Select(e => new ElementoParaIa(e.Tipo, e.Nome, e.Situacao, e.Descricao, e.AtualizadoEm))
            .ToListAsync(cancelamento);
        var personagens = await db.Personagens.AsNoTracking()
            .Where(p => p.CampanhaId == campanhaId)
            .OrderBy(p => p.CriadoEm)
            .Select(p => p.Nome)
            .ToListAsync(cancelamento);
        var ultima = await SessoesEndpoints.UltimaEncerradaAsync(db, campanhaId, cancelamento);
        return new CampanhaParaIa(
            campanha.Nome, campanha.Sistema, campanha.Edicao, campanha.Ambientacao, campanha.HistoriaTroncal, elementos, personagens, ultima);
    }

    /// <summary>
    /// A campanha é do mestre (regra 1) e a conversa é de preparação desta campanha. A conversa da
    /// Mesa tem rotas próprias, e pelas da preparação responde 404 (decisão 4 da fatia 6).
    /// </summary>
    internal static async Task<Conversa?> ConversaDoMestreAsync(
        AppDbContext db, ClaimsPrincipal principal, Guid campanhaId, Guid conversaId, CancellationToken cancelamento, bool rastrear = false)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return null;
        }

        var consulta = rastrear ? db.Conversas : db.Conversas.AsNoTracking();
        return await consulta.SingleOrDefaultAsync(
            c => c.Id == conversaId && c.CampanhaId == campanhaId && c.Modo == ModoDaConversa.Preparacao, cancelamento);
    }

    private static MensagemResposta Resposta(MensagemDaConversa m, FonteGuardada[] fontes) =>
        new(m.Id, m.Papel, m.Texto, m.Situacao, m.CriadaEm, fontes);

    private static ProblemHttpResult Limite(string mensagem) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: mensagem);
}
