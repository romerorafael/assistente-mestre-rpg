using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Consulta;
using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Preparacao;

/// <summary>
/// <see cref="NomeDoElemento"/> é o nome atual do elemento que a proposta marca ou completa
/// (ADR 0017): a tela mostra a quem a IA ligou a mudança, para o mestre conferir.
/// </summary>
public sealed record PropostaResposta(
    Guid Id,
    Guid? ConversaId,
    Guid? SessaoId,
    TipoDeProposta Tipo,
    TipoDeElemento? TipoDoElemento,
    string? Nome,
    string Texto,
    Guid? ElementoId,
    string? NomeDoElemento,
    DateTimeOffset CriadaEm,
    uint Versao);

/// <summary>Descartadas: itens que a IA devolveu e não passaram na conferência (ADR 0015).</summary>
public sealed record PropostasGeradas(PropostaResposta[] Propostas, int Descartadas);

/// <summary>O que o mestre aprova, já com as edições. Tipo e nome só valem para novo elemento.</summary>
public sealed class AprovacaoDaProposta
{
    [EnumDataType(typeof(TipoDeElemento), ErrorMessage = "Tipo inválido.")]
    public TipoDeElemento? TipoDoElemento { get; set; }

    [MaxLength(Proposta.TamanhoMaximoNome, ErrorMessage = "Texto longo demais.")]
    public string? Nome { get; set; }

    [Required(ErrorMessage = "Escreva o texto.")]
    [MaxLength(Proposta.TamanhoMaximoTexto, ErrorMessage = "Texto longo demais.")]
    public string Texto { get; set; } = string.Empty;

    public uint Versao { get; set; }
}

public sealed record PropostaAprovada(Guid? ElementoId);

public static class PropostasEndpoints
{
    public static RouteGroupBuilder MapPropostas(this RouteGroupBuilder api)
    {
        api.MapPost("/campanhas/{campanhaId:guid}/conversas/{conversaId:guid}/propostas", GerarAsync)
            .WithTags("Preparação")
            .RequireAuthorization()
            .WithSummary("Pede à IA propostas a partir das últimas mensagens da conversa. Nada muda na campanha.");

        var propostas = api.MapGroup("/campanhas/{campanhaId:guid}/propostas")
            .WithTags("Preparação")
            .RequireAuthorization();
        propostas.MapGet("/", ListarAsync)
            .WithSummary("Propostas pendentes da campanha, das mais antigas para as mais novas.");
        propostas.MapPost("/{propostaId:guid}/aprovar", AprovarAsync)
            .WithSummary("Aprova a proposta, com as edições do mestre, e aplica a mudança na campanha.");
        propostas.MapPost("/{propostaId:guid}/recusar", RecusarAsync)
            .WithSummary("Recusa a proposta. Ela fica registrada.");
        return propostas;
    }

    private static async Task<Results<Ok<PropostasGeradas>, NotFound, ProblemHttpResult>> GerarAsync(
        Guid campanhaId,
        Guid conversaId,
        ClaimsPrincipal principal,
        AppDbContext db,
        IModeloDeLinguagem modelo,
        IOptions<PreparacaoOpcoes> opcoes,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        var conversa = await ConversasEndpoints.ConversaDoMestreAsync(db, principal, campanhaId, conversaId, cancelamento);
        if (conversa is null)
        {
            return TypedResults.NotFound();
        }

        var limites = opcoes.Value;
        var pendentes = await db.Propostas
            .Where(p => p.CampanhaId == campanhaId && p.Situacao == SituacaoDaProposta.Pendente)
            .Select(p => new { p.Tipo, p.Nome })
            .ToListAsync(cancelamento);
        if (pendentes.Count >= limites.PropostasPendentes)
        {
            return Conflito($"Já há {pendentes.Count} propostas pendentes. Aprove ou recuse algumas antes de pedir mais.");
        }

        var mensagens = (await db.Mensagens.AsNoTracking()
                .Where(m => m.ConversaId == conversaId && m.Situacao != SituacaoDaMensagem.Falhou)
                .OrderByDescending(m => m.Id)
                .Take(limites.MensagensNasPropostas * 2)
                .Select(m => new MensagemAnterior(m.Papel, m.Texto))
                .ToListAsync(cancelamento))
            .AsEnumerable()
            .Reverse()
            .ToList();
        if (!mensagens.Any(m => m.Papel == PapelNaConversa.Assistente))
        {
            return Conflito("Converse com a IA antes de pedir propostas.");
        }

        var campanha = await db.Campanhas.AsNoTracking().SingleAsync(c => c.Id == campanhaId, cancelamento);
        var nomes = await db.ElementosDaHistoria.AsNoTracking()
            .Where(e => e.CampanhaId == campanhaId)
            .Select(e => e.Nome)
            .ToListAsync(cancelamento);
        // Nomes de propostas ainda pendentes também contam: pedir de novo não repete a mesma.
        nomes.AddRange(pendentes.Where(p => p.Nome != null).Select(p => p.Nome!));

        var maximo = limites.PropostasPorPedido;
        var pedido = InstrucoesDePropostas.Montar(
            new CampanhaParaPropostas(campanha.Nome, campanha.Ambientacao, campanha.HistoriaTroncal, nomes), mensagens, limites);
        string json;
        try
        {
            json = await modelo.GerarJsonAsync(pedido, InstrucoesDePropostas.Esquema(maximo), limites.TokensDasPropostas, cancelamento);
        }
        catch (IaIndisponivelException e)
        {
            return ConsultaEndpoints.IaIndisponivel(e);
        }

        var leitura = InstrucoesDePropostas.Ler(json, nomes, Math.Min(maximo, limites.PropostasPendentes - pendentes.Count));
        var agora = relogio.GetUtcNow();
        // Um milissegundo a mais para cada uma: o UUID v7 só ordena até o milissegundo, e a lista
        // (ordenada pelo id) precisa manter a ordem em que a IA propôs.
        var novas = leitura.Propostas
            .Select((p, i) => Proposta.Criar(campanhaId, conversaId, p.Tipo, p.TipoDoElemento, p.Nome, p.Texto, agora.AddMilliseconds(i)))
            .ToList();
        db.Propostas.AddRange(novas);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(new PropostasGeradas(novas.Select(p => Resposta(p, null)).ToArray(), leitura.Descartadas));
    }

    private static async Task<Results<Ok<PropostaResposta[]>, NotFound>> ListarAsync(
        Guid campanhaId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var propostas = await db.Propostas.AsNoTracking()
            .Where(p => p.CampanhaId == campanhaId && p.Situacao == SituacaoDaProposta.Pendente)
            .OrderBy(p => p.Id)
            .ToListAsync(cancelamento);
        var nomes = await NomesDosElementosAsync(db, campanhaId, propostas, cancelamento);
        return TypedResults.Ok(propostas.Select(p => Resposta(p, nomes)).ToArray());
    }

    /// <summary>
    /// Proposta e mudança vão no mesmo SaveChanges, que é uma transação: ou as duas ficam, ou
    /// nenhuma. A versão lida pela tela impede aprovar duas vezes a partir de duas abas.
    /// </summary>
    private static async Task<Results<Ok<PropostaAprovada>, NotFound, ValidationProblem, ProblemHttpResult>> AprovarAsync(
        Guid campanhaId,
        Guid propostaId,
        AprovacaoDaProposta requisicao,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var proposta = await db.Propostas.SingleOrDefaultAsync(p => p.Id == propostaId && p.CampanhaId == campanhaId, cancelamento);
        if (proposta is null)
        {
            return TypedResults.NotFound();
        }

        if (proposta.Situacao != SituacaoDaProposta.Pendente)
        {
            return Conflito("Esta proposta já foi decidida.");
        }

        db.Entry(proposta).Property(p => p.Versao).OriginalValue = requisicao.Versao;
        var agora = relogio.GetUtcNow();
        Guid? elementoId = null;
        if (proposta.CriaElemento)
        {
            if (string.IsNullOrWhiteSpace(requisicao.Nome))
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["Nome"] = ["Informe o nome."] });
            }

            var limite = ElementosEndpoints.ElementosPorCampanha;
            if (await db.ElementosDaHistoria.CountAsync(e => e.CampanhaId == campanhaId, cancelamento) >= limite)
            {
                return Conflito($"Limite de {limite} elementos por campanha atingido.");
            }

            var elemento = ElementoDaHistoria.Criar(campanhaId, new DadosDoElemento
            {
                Tipo = requisicao.TipoDoElemento ?? proposta.TipoDoElemento ?? TipoDeElemento.Outro,
                Nome = requisicao.Nome,
                Descricao = requisicao.Texto,
                // Regra 8: o que a preparação sugere ainda não aconteceu. No encerramento, o elemento
                // saiu do resumo do que foi jogado (ADR 0017).
                Situacao = proposta.Tipo == TipoDeProposta.NovoElementoOcorrido ? SituacaoDoElemento.Ocorrido : SituacaoDoElemento.Planejado,
            }, agora);
            db.ElementosDaHistoria.Add(elemento);
            elementoId = elemento.Id;
        }
        else if (proposta.AlteraElemento)
        {
            // O elemento vem rastreado: se o mestre o alterou em outra aba depois da leitura, o
            // xmin dele também vai no UPDATE, e o SaveChanges dá 409 sem mudar nada.
            var elemento = proposta.ElementoId is { } alvo
                ? await db.ElementosDaHistoria.SingleOrDefaultAsync(e => e.Id == alvo && e.CampanhaId == campanhaId, cancelamento)
                : null;
            if (elemento is null)
            {
                return Conflito("O elemento desta proposta foi excluído. Recuse a proposta.");
            }

            if (proposta.Tipo == TipoDeProposta.MarcarComoOcorrido)
            {
                elemento.MarcarComoOcorrido(agora);
            }
            else if (!elemento.AcrescentarNaDescricao(requisicao.Texto, agora))
            {
                return Conflito(
                    $"O texto passaria do limite da descrição do elemento ({ElementoDaHistoria.TamanhoMaximoDescricao:N0} caracteres). Encurte o acréscimo ou a descrição.");
            }

            elementoId = elemento.Id;
        }
        else
        {
            var naHistoria = proposta.Tipo == TipoDeProposta.AcrescimoNaHistoriaTroncal;
            var campanha = await db.Campanhas.SingleAsync(c => c.Id == campanhaId, cancelamento);
            if (!campanha.Acrescentar(naHistoria, requisicao.Texto, agora))
            {
                var (campo, maximo) = naHistoria
                    ? ("da história troncal", Campanha.TamanhoMaximoHistoriaTroncal)
                    : ("da ambientação", Campanha.TamanhoMaximoAmbientacao);
                return Conflito($"O texto passaria do limite {campo} ({maximo:N0} caracteres). Encurte o acréscimo ou a campanha.");
            }
        }

        proposta.Aprovar(requisicao.TipoDoElemento, requisicao.Nome, requisicao.Texto, elementoId, agora);
        try
        {
            await db.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflito("A proposta ou a campanha mudou em outra aba. Recarregue a página e tente de novo.");
        }

        return TypedResults.Ok(new PropostaAprovada(elementoId));
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> RecusarAsync(
        Guid campanhaId, Guid propostaId, ClaimsPrincipal principal, AppDbContext db, TimeProvider relogio, CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var agora = relogio.GetUtcNow();
        var recusadas = await db.Propostas
            .Where(p => p.Id == propostaId && p.CampanhaId == campanhaId && p.Situacao == SituacaoDaProposta.Pendente)
            .ExecuteUpdateAsync(
                p => p.SetProperty(x => x.Situacao, SituacaoDaProposta.Recusada).SetProperty(x => x.DecididaEm, agora),
                cancelamento);
        if (recusadas > 0)
        {
            return TypedResults.NoContent();
        }

        var existe = await db.Propostas.AnyAsync(p => p.Id == propostaId && p.CampanhaId == campanhaId, cancelamento);
        return existe ? Conflito("Esta proposta já foi decidida.") : TypedResults.NotFound();
    }

    /// <summary>Nome atual dos elementos que as propostas marcam ou completam.</summary>
    public static async Task<Dictionary<Guid, string>> NomesDosElementosAsync(
        AppDbContext db, Guid campanhaId, IEnumerable<Proposta> propostas, CancellationToken cancelamento)
    {
        var ids = propostas.Where(p => p.AlteraElemento && p.ElementoId != null).Select(p => p.ElementoId!.Value).Distinct().ToArray();
        return ids.Length == 0
            ? []
            : await db.ElementosDaHistoria.AsNoTracking()
                .Where(e => e.CampanhaId == campanhaId && ids.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id, e => e.Nome, cancelamento);
    }

    public static PropostaResposta Resposta(Proposta p, IReadOnlyDictionary<Guid, string>? nomes) =>
        new(
            p.Id,
            p.ConversaId,
            p.SessaoId,
            p.Tipo,
            p.TipoDoElemento,
            p.Nome,
            p.Texto,
            p.ElementoId,
            p.AlteraElemento && p.ElementoId is { } id && nomes?.GetValueOrDefault(id) is { } nome ? nome : null,
            p.CriadaEm,
            p.Versao);

    private static ProblemHttpResult Conflito(string mensagem) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: mensagem);
}
