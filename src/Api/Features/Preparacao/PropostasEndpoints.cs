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

public sealed record PropostaResposta(
    Guid Id,
    Guid? ConversaId,
    TipoDeProposta Tipo,
    TipoDeElemento? TipoDoElemento,
    string? Nome,
    string Texto,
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
        return TypedResults.Ok(new PropostasGeradas(novas.Select(Resposta).ToArray(), leitura.Descartadas));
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
        return TypedResults.Ok(propostas.Select(Resposta).ToArray());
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
        if (proposta.Tipo == TipoDeProposta.NovoElemento)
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
                Situacao = SituacaoDoElemento.Planejado, // regra 8: o que a IA sugere ainda não aconteceu
            }, agora);
            db.ElementosDaHistoria.Add(elemento);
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

    private static PropostaResposta Resposta(Proposta p) =>
        new(p.Id, p.ConversaId, p.Tipo, p.TipoDoElemento, p.Nome, p.Texto, p.CriadaEm, p.Versao);

    private static ProblemHttpResult Conflito(string mensagem) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: mensagem);
}
