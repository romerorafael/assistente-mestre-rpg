using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Encerramento;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.Features.Sessoes;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;

namespace AssistenteMestre.Api.IntegrationTests.Encerramento;

/// <summary>Propostas do encerramento (ADR 0017), com o modelo falso devolvendo o JSON.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class PropostasDoEncerramentoTests(ApiFactory api) : IDisposable
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public void Dispose() => api.Modelo.Restaurar();

    private static string Item(string tipo, string elemento, string texto, string nome = "", string tipoDoElemento = "pnj") =>
        $$"""{"tipo":"{{tipo}}","elemento":"{{elemento}}","tipo_do_elemento":"{{tipoDoElemento}}","nome":"{{nome}}","texto":"{{texto}}"}""";

    private static string Lista(params string[] itens) => $$"""{"propostas":[{{string.Join(',', itens)}}]}""";

    private sealed record Cenario(ClienteApi Mestre, Guid CampanhaId, SessaoResposta Sessao, ElementoResposta Padre);

    /// <summary>
    /// Campanha com um PNJ planejado e uma sessão encerrada cujo resumo cita o PNJ: ele é o [E1].
    /// </summary>
    private async Task<Cenario> PrepararAsync(string resumo = "O padre Anselmo apareceu no mercado e virou aliado.")
    {
        var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        using var criar = await mestre.CriarElementoAsync(campanha.Id, new DadosDoElemento
        {
            Tipo = TipoDeElemento.Pnj, Nome = "Padre Anselmo", Descricao = "Guarda a chave.",
        });
        var padre = (await criar.Content.ReadFromJsonAsync<ElementoResposta>(ClienteApi.Json, Cancelamento))!;
        await mestre.CriarElementoComSucessoAsync(campanha.Id, "Torre", TipoDeElemento.Local);
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id, null, "Cena na igreja.");
        sessao = await ResumirAsync(mestre, campanha.Id, sessao, resumo);
        return new(mestre, campanha.Id, sessao, padre);
    }

    private static async Task<SessaoResposta> ResumirAsync(ClienteApi mestre, Guid campanhaId, SessaoResposta sessao, string? resumo)
    {
        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanhaId}/sessoes/{sessao.Id}/resumo",
            new ResumoDaSessao { Resumo = resumo, Versao = sessao.Versao },
            Cancelamento);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<SessaoResposta>(ClienteApi.Json, Cancelamento))!;
    }

    private static async Task<(HttpResponseMessage Resposta, PropostasDoEncerramento? Geradas)> GerarAsync(
        ClienteApi mestre, Guid campanhaId, Guid sessaoId)
    {
        var resposta = await mestre.Http.PostAsync(
            new Uri($"/api/campanhas/{campanhaId}/sessoes/{sessaoId}/propostas", UriKind.Relative), null, Cancelamento);
        var geradas = resposta.IsSuccessStatusCode
            ? await resposta.Content.ReadFromJsonAsync<PropostasDoEncerramento>(ClienteApi.Json, Cancelamento)
            : null;
        return (resposta, geradas);
    }

    private async Task<PropostaResposta[]> GerarComSucessoAsync(Cenario cenario, params string[] itens)
    {
        api.Modelo.Json = Lista(itens);
        var (resposta, geradas) = await GerarAsync(cenario.Mestre, cenario.CampanhaId, cenario.Sessao.Id);
        resposta.Dispose();
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return geradas!.Propostas;
    }

    private static Task<HttpResponseMessage> AprovarAsync(ClienteApi mestre, Guid campanhaId, PropostaResposta proposta, string? texto = null) =>
        mestre.Http.PostAsJsonAsync(
            $"/api/campanhas/{campanhaId}/propostas/{proposta.Id}/aprovar",
            new AprovacaoDaProposta
            {
                TipoDoElemento = proposta.TipoDoElemento, Nome = proposta.Nome, Texto = texto ?? proposta.Texto, Versao = proposta.Versao,
            },
            Cancelamento);

    private static async Task<ElementoResposta> ElementoAsync(ClienteApi mestre, Guid campanhaId, string nome) =>
        (await mestre.ListarElementosAsync(campanhaId))!.Single(e => e.Nome == nome);

    [Fact]
    public async Task GeraComONumeroTraduzidoEListaComONomeDoElemento()
    {
        var cenario = await PrepararAsync();

        var geradas = await GerarComSucessoAsync(
            cenario,
            Item("ocorreu", "E1", "O padre apareceu no mercado."),
            Item("acrescimo_no_elemento", "E1", "Virou aliado do grupo depois do mercado."),
            Item("novo_elemento", "", "Guarda do estacionamento que viu os vultos.", "Guarda Nunes"),
            Item("historia_troncal", "", "Os vultos chegaram ao centro da cidade."));
        using var listar = await cenario.Mestre.Http.GetAsync(
            new Uri($"/api/campanhas/{cenario.CampanhaId}/propostas", UriKind.Relative), Cancelamento);
        var lista = (await listar.Content.ReadFromJsonAsync<PropostaResposta[]>(ClienteApi.Json, Cancelamento))!;

        Assert.Equal(
            [
                TipoDeProposta.MarcarComoOcorrido,
                TipoDeProposta.AcrescimoNoElemento,
                TipoDeProposta.NovoElementoOcorrido,
                TipoDeProposta.AcrescimoNaHistoriaTroncal,
            ],
            lista.Select(p => p.Tipo));
        Assert.All(lista, p => Assert.Equal(cenario.Sessao.Id, p.SessaoId));
        Assert.All(lista, p => Assert.Null(p.ConversaId));
        Assert.Equal([cenario.Padre.Id, cenario.Padre.Id, null, null], lista.Select(p => p.ElementoId));
        Assert.Equal(["Padre Anselmo", "Padre Anselmo", null, null], lista.Select(p => p.NomeDoElemento));
        Assert.Equal(lista.Select(p => p.NomeDoElemento), geradas.Select(p => p.NomeDoElemento));
        // Nada muda na campanha antes da aprovação.
        Assert.Equal(SituacaoDoElemento.Planejado, (await ElementoAsync(cenario.Mestre, cenario.CampanhaId, "Padre Anselmo")).Situacao);
    }

    [Fact]
    public async Task PromptTemOResumoEAListaSemFichaNemAnotacoes()
    {
        var cenario = await PrepararAsync();
        using var ficha = await cenario.Mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{cenario.CampanhaId}/elementos/{cenario.Padre.Id}/ficha",
            new AlteracaoDaFicha { Ficha = "SEGREDO-DA-FICHA", Versao = cenario.Padre.Versao },
            Cancelamento);
        var campanha = (await cenario.Mestre.Http.GetFromJsonAsync<CampanhaResposta>(
            $"/api/campanhas/{cenario.CampanhaId}", ClienteApi.Json, Cancelamento))!;
        using var anotar = await cenario.Mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{cenario.CampanhaId}",
            new AlteracaoDaCampanha { Nome = campanha.Nome, Anotacoes = "SEGREDO-DAS-ANOTACOES", Versao = campanha.Versao },
            Cancelamento);

        await GerarComSucessoAsync(cenario);
        var prompt = string.Join('\n', api.Modelo.UltimasMensagens!.Select(m => m.Conteudo));

        Assert.Equal(HttpStatusCode.OK, ficha.StatusCode);
        Assert.Equal(HttpStatusCode.OK, anotar.StatusCode);
        Assert.Contains("[E1] pnj, planejado: Padre Anselmo — Guarda a chave.", prompt, StringComparison.Ordinal);
        Assert.Contains("[E2] local, planejado: Torre", prompt, StringComparison.Ordinal);
        Assert.Contains("O padre Anselmo apareceu no mercado e virou aliado.", prompt, StringComparison.Ordinal);
        Assert.Contains("Cena na igreja.", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("SEGREDO", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AprovarMarcaComoOcorridoAcrescentaECriaOcorrido()
    {
        var cenario = await PrepararAsync();
        var geradas = await GerarComSucessoAsync(
            cenario,
            Item("ocorreu", "E1", "O padre apareceu no mercado."),
            Item("acrescimo_no_elemento", "E1", "Virou aliado do grupo depois do mercado."),
            Item("novo_elemento", "", "Guarda do estacionamento que viu os vultos.", "Guarda Nunes"));

        foreach (var proposta in geradas)
        {
            using var aprovar = await AprovarAsync(
                cenario.Mestre, cenario.CampanhaId, proposta, proposta.Tipo == TipoDeProposta.AcrescimoNoElemento ? "Virou aliado (editado)." : null);
            Assert.Equal(HttpStatusCode.OK, aprovar.StatusCode);
        }

        var padre = await ElementoAsync(cenario.Mestre, cenario.CampanhaId, "Padre Anselmo");
        var guarda = await ElementoAsync(cenario.Mestre, cenario.CampanhaId, "Guarda Nunes");
        Assert.Equal(SituacaoDoElemento.Ocorrido, padre.Situacao);
        Assert.Equal("Guarda a chave.\n\nVirou aliado (editado).", padre.Descricao);
        Assert.Equal(SituacaoDoElemento.Ocorrido, guarda.Situacao);
        Assert.Equal("Guarda do estacionamento que viu os vultos.", guarda.Descricao);
        Assert.Equal(
            SituacaoDoElemento.Planejado, (await ElementoAsync(cenario.Mestre, cenario.CampanhaId, "Torre")).Situacao);
    }

    [Fact]
    public async Task AcrescimoQueNaoCabeNaAprovacaoRecebe409EFicaPendente()
    {
        var cenario = await PrepararAsync();
        var proposta = Assert.Single(await GerarComSucessoAsync(cenario, Item("acrescimo_no_elemento", "E1", "Virou aliado do grupo.")));
        var padre = await ElementoAsync(cenario.Mestre, cenario.CampanhaId, "Padre Anselmo");
        var quaseCheia = new string('b', ElementoDaHistoria.TamanhoMaximoDescricao - 10);
        using var encher = await cenario.Mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{cenario.CampanhaId}/elementos/{padre.Id}",
            new AlteracaoDoElemento { Tipo = padre.Tipo, Nome = padre.Nome, Descricao = quaseCheia, Versao = padre.Versao },
            Cancelamento);

        using var aprovar = await AprovarAsync(cenario.Mestre, cenario.CampanhaId, proposta);
        var depois = await ElementoAsync(cenario.Mestre, cenario.CampanhaId, "Padre Anselmo");
        var pendentes = await cenario.Mestre.Http.GetFromJsonAsync<PropostaResposta[]>(
            $"/api/campanhas/{cenario.CampanhaId}/propostas", ClienteApi.Json, Cancelamento);

        Assert.Equal(HttpStatusCode.OK, encher.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, aprovar.StatusCode);
        Assert.Equal(quaseCheia, depois.Descricao);
        Assert.Equal(proposta.Id, Assert.Single(pendentes!).Id);
    }

    [Fact]
    public async Task ElementoExcluidoNaoDeixaAprovar()
    {
        var cenario = await PrepararAsync();
        var proposta = Assert.Single(await GerarComSucessoAsync(cenario, Item("ocorreu", "E1", "O padre apareceu no mercado.")));
        (await cenario.Mestre.Http.DeleteAsync(
                new Uri($"/api/campanhas/{cenario.CampanhaId}/elementos/{cenario.Padre.Id}", UriKind.Relative), Cancelamento))
            .EnsureSuccessStatusCode();

        using var aprovar = await AprovarAsync(cenario.Mestre, cenario.CampanhaId, proposta);
        var pendente = Assert.Single((await cenario.Mestre.Http.GetFromJsonAsync<PropostaResposta[]>(
            $"/api/campanhas/{cenario.CampanhaId}/propostas", ClienteApi.Json, Cancelamento))!);

        Assert.Equal(HttpStatusCode.Conflict, aprovar.StatusCode);
        Assert.Null(pendente.ElementoId);
        Assert.Null(pendente.NomeDoElemento);
    }

    [Fact]
    public async Task SemResumoRecebe409SemChamarAIa()
    {
        var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id);
        var chamadas = api.Modelo.Chamadas;

        var (resposta, _) = await GerarAsync(mestre, campanha.Id, sessao.Id);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal(chamadas, api.Modelo.Chamadas);
    }

    [Fact]
    public async Task OutroMestreESessaoDeOutraCampanhaRecebem404SemChamarAIa()
    {
        var cenario = await PrepararAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var outraCampanha = await cenario.Mestre.CriarCampanhaComSucessoAsync("Outra");
        var chamadas = api.Modelo.Chamadas;

        var (deOutro, _) = await GerarAsync(outro, cenario.CampanhaId, cenario.Sessao.Id);
        var (porOutraCampanha, _) = await GerarAsync(cenario.Mestre, outraCampanha.Id, cenario.Sessao.Id);

        Assert.Equal(HttpStatusCode.NotFound, deOutro.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, porOutraCampanha.StatusCode);
        Assert.Equal(chamadas, api.Modelo.Chamadas);
    }

    [Fact]
    public async Task IaIndisponivelRecebe503SemGuardarNada()
    {
        var cenario = await PrepararAsync();
        api.Modelo.FalharNoJson = true;

        var (resposta, _) = await GerarAsync(cenario.Mestre, cenario.CampanhaId, cenario.Sessao.Id);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        Assert.Equal(0, await api.ContarAsync(db => db.Propostas.Count(p => p.SessaoId == cenario.Sessao.Id)));
    }

    [Fact]
    public async Task PedirDeNovoNaoRepeteAsPendentes()
    {
        var cenario = await PrepararAsync();
        var itens = new[]
        {
            Item("ocorreu", "E1", "O padre apareceu no mercado."),
            Item("novo_elemento", "", "Guarda do estacionamento que viu os vultos.", "Guarda Nunes"),
        };
        await GerarComSucessoAsync(cenario, itens);

        api.Modelo.Json = Lista(itens);
        var (resposta, geradas) = await GerarAsync(cenario.Mestre, cenario.CampanhaId, cenario.Sessao.Id);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Empty(geradas!.Propostas);
        Assert.Equal(2, geradas.Descartadas);
    }

    [Fact]
    public async Task ExcluirASessaoMantemAPropostaSemASessao()
    {
        var cenario = await PrepararAsync();
        var proposta = Assert.Single(await GerarComSucessoAsync(cenario, Item("ocorreu", "E1", "O padre apareceu no mercado.")));

        (await cenario.Mestre.Http.DeleteAsync(
                new Uri($"/api/campanhas/{cenario.CampanhaId}/sessoes/{cenario.Sessao.Id}", UriKind.Relative), Cancelamento))
            .EnsureSuccessStatusCode();
        var guardada = await api.ConsultarAsync(db => db.Propostas.AsNoTracking().Single(p => p.Id == proposta.Id));

        Assert.Null(guardada.SessaoId);
        Assert.Equal(SituacaoDaProposta.Pendente, guardada.Situacao);
    }
}
