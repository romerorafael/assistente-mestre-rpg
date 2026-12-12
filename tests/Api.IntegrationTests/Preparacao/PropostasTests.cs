using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.Infraestrutura.Ia;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests.Preparacao;

/// <summary>Propostas da preparação (ADR 0015), com o modelo falso devolvendo o JSON.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class PropostasTests(ApiFactory api) : IDisposable
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public void Dispose() => api.Modelo.Restaurar();

    private static string Item(string tipo, string nome, string texto, string tipoDoElemento = "pnj") =>
        $$"""{"tipo":"{{tipo}}","tipo_do_elemento":"{{tipoDoElemento}}","nome":"{{nome}}","texto":"{{texto}}"}""";

    private static string Lista(params string[] itens) => $$"""{"propostas":[{{string.Join(',', itens)}}]}""";

    /// <summary>Mestre com uma campanha e uma conversa que já tem uma resposta da IA.</summary>
    private async Task<(ClienteApi Mestre, CampanhaResposta Campanha, ConversaResumo Conversa)> PrepararAsync()
    {
        var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var conversa = await mestre.CriarConversaComSucessoAsync(campanha.Id);
        var (resposta, _) = await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "Crie a guardiã da ponte");
        resposta.Dispose();
        return (mestre, campanha, conversa);
    }

    private static async Task<(HttpResponseMessage Resposta, PropostasGeradas? Geradas)> GerarAsync(
        ClienteApi mestre, Guid campanhaId, Guid conversaId)
    {
        var resposta = await mestre.Http.PostAsync(
            new Uri($"/api/campanhas/{campanhaId}/conversas/{conversaId}/propostas", UriKind.Relative), null, Cancelamento);
        var geradas = resposta.IsSuccessStatusCode
            ? await resposta.Content.ReadFromJsonAsync<PropostasGeradas>(ClienteApi.Json, Cancelamento)
            : null;
        return (resposta, geradas);
    }

    private async Task<(ClienteApi Mestre, CampanhaResposta Campanha, ConversaResumo Conversa, PropostaResposta[] Propostas)> GerarComSucessoAsync(
        params string[] itens)
    {
        var (mestre, campanha, conversa) = await PrepararAsync();
        api.Modelo.Json = Lista(itens);
        var (resposta, geradas) = await GerarAsync(mestre, campanha.Id, conversa.Id);
        resposta.Dispose();
        return (mestre, campanha, conversa, geradas!.Propostas);
    }

    private static async Task<PropostaResposta[]?> ListarAsync(ClienteApi mestre, Guid campanhaId)
    {
        using var resposta = await mestre.Http.GetAsync(new Uri($"/api/campanhas/{campanhaId}/propostas", UriKind.Relative), Cancelamento);
        return resposta.IsSuccessStatusCode
            ? await resposta.Content.ReadFromJsonAsync<PropostaResposta[]>(ClienteApi.Json, Cancelamento)
            : null;
    }

    private static Task<HttpResponseMessage> AprovarAsync(
        ClienteApi mestre, Guid campanhaId, PropostaResposta proposta, string? texto = null, string? nome = null, TipoDeElemento? tipo = null, uint? versao = null) =>
        mestre.Http.PostAsJsonAsync(
            $"/api/campanhas/{campanhaId}/propostas/{proposta.Id}/aprovar",
            new AprovacaoDaProposta
            {
                TipoDoElemento = tipo ?? proposta.TipoDoElemento,
                Nome = nome ?? proposta.Nome,
                Texto = texto ?? proposta.Texto,
                Versao = versao ?? proposta.Versao,
            },
            Cancelamento);

    private static Task<HttpResponseMessage> RecusarAsync(ClienteApi mestre, Guid campanhaId, Guid propostaId) =>
        mestre.Http.PostAsync(new Uri($"/api/campanhas/{campanhaId}/propostas/{propostaId}/recusar", UriKind.Relative), null, Cancelamento);

    [Fact]
    public async Task GeraConfereEListaAsPendentes()
    {
        var (mestre, campanha, conversa) = await PrepararAsync();
        using var _ = mestre;
        await mestre.CriarElementoComSucessoAsync(campanha.Id, nome: "Torre antiga");
        api.Modelo.Json = Lista(
            Item("elemento", "Guardiã Ruth", "Vigia a ponte."),
            Item("elemento", "torre antiga", "Já existe na campanha."),
            Item("historia_troncal", "", "O grupo conheceu Ruth."));

        var (resposta, geradas) = await GerarAsync(mestre, campanha.Id, conversa.Id);
        resposta.Dispose();
        var lista = await ListarAsync(mestre, campanha.Id);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(1, geradas!.Descartadas);
        Assert.Equal(
            [(TipoDeProposta.NovoElemento, "Guardiã Ruth"), (TipoDeProposta.AcrescimoNaHistoriaTroncal, (string?)null)],
            geradas.Propostas.Select(p => (p.Tipo, p.Nome)));
        Assert.All(geradas.Propostas, p => Assert.Equal(conversa.Id, p.ConversaId));
        Assert.Equal(geradas.Propostas.Select(p => p.Id), lista!.Select(p => p.Id));

        // A IA recebeu a conversa e os nomes que já existem, com o esquema do formato.
        var usuario = api.Modelo.UltimasMensagens![^1].Conteudo;
        Assert.Contains("Crie a guardiã da ponte", usuario, StringComparison.Ordinal);
        Assert.Contains("- Torre antiga", usuario, StringComparison.Ordinal);
        Assert.Contains("\"maxItems\":5", api.Modelo.UltimoEsquema!.Value.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PedirDeNovoNaoRepeteNomeDePropostaPendente()
    {
        var (mestre, campanha, conversa, _) = await GerarComSucessoAsync(Item("elemento", "Guardiã Ruth", "Vigia a ponte."));
        using var _ = mestre;

        var (resposta, geradas) = await GerarAsync(mestre, campanha.Id, conversa.Id); // o modelo falso repete o mesmo JSON
        resposta.Dispose();

        Assert.Empty(geradas!.Propostas);
        Assert.Equal(1, geradas.Descartadas);
        Assert.Contains("- Guardiã Ruth", api.Modelo.UltimasMensagens![^1].Conteudo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SemRespostaDaIaNaConversaNaoChamaAIa()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var conversa = await mestre.CriarConversaComSucessoAsync(campanha.Id);
        var chamadas = api.Modelo.Chamadas;

        var (resposta, _) = await GerarAsync(mestre, campanha.Id, conversa.Id);
        resposta.Dispose();

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal(chamadas, api.Modelo.Chamadas);
    }

    [Fact]
    public async Task IaDesligadaDa503ENaoGuardaNada()
    {
        var (mestre, campanha, conversa) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.FalharNoJson = true;

        var (resposta, _) = await GerarAsync(mestre, campanha.Id, conversa.Id);
        resposta.Dispose();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        Assert.Empty((await ListarAsync(mestre, campanha.Id))!);
    }

    [Fact]
    public async Task AprovarElementoComEdicaoCriaPlanejadoUmaVezSo()
    {
        var (mestre, campanha, _, propostas) = await GerarComSucessoAsync(Item("elemento", "Ruth", "Vigia a ponte.", "pnj"));
        using var _ = mestre;
        var proposta = Assert.Single(propostas);

        using var aprovar = await AprovarAsync(mestre, campanha.Id, proposta, "Vigia a ponte velha.", "Velha Ruth", TipoDeElemento.Criatura);
        var aprovada = await aprovar.Content.ReadFromJsonAsync<PropostaAprovada>(ClienteApi.Json, Cancelamento);
        using var deNovo = await AprovarAsync(mestre, campanha.Id, proposta);
        var elementos = await mestre.ListarElementosAsync(campanha.Id);

        Assert.Equal(HttpStatusCode.OK, aprovar.StatusCode);
        var elemento = Assert.Single(elementos!);
        Assert.Equal(aprovada!.ElementoId, elemento.Id);
        Assert.Equal(
            (TipoDeElemento.Criatura, "Velha Ruth", "Vigia a ponte velha.", SituacaoDoElemento.Planejado),
            (elemento.Tipo, elemento.Nome, elemento.Descricao, elemento.Situacao));
        Assert.Empty((await ListarAsync(mestre, campanha.Id))!);
        Assert.Equal(HttpStatusCode.Conflict, deNovo.StatusCode);
    }

    [Fact]
    public async Task ElementoSemNomeERecusadoNaValidacao()
    {
        var (mestre, campanha, _, propostas) = await GerarComSucessoAsync(Item("elemento", "Ruth", "Vigia a ponte."));
        using var _ = mestre;

        using var aprovar = await AprovarAsync(mestre, campanha.Id, propostas[0], nome: "   ");

        Assert.Equal(HttpStatusCode.BadRequest, aprovar.StatusCode);
        Assert.Empty((await mestre.ListarElementosAsync(campanha.Id))!);
        Assert.Single((await ListarAsync(mestre, campanha.Id))!);
    }

    [Fact]
    public async Task AprovarAcrescimoJuntaAoFimDaHistoriaTroncal()
    {
        var (mestre, campanha, _, propostas) = await GerarComSucessoAsync(
            Item("historia_troncal", "", "O grupo conheceu Ruth."), Item("ambientacao", "", "A ponte range."));
        using var _ = mestre;
        await AlterarCampanhaAsync(mestre, campanha, historia: "Começo da história.");

        using var historia = await AprovarAsync(mestre, campanha.Id, propostas[0]);
        using var ambientacao = await AprovarAsync(mestre, campanha.Id, propostas[1], "A ponte range com o vento.");
        var atual = await mestre.ObterCampanhaAsync(campanha.Id);

        Assert.Equal(HttpStatusCode.OK, historia.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ambientacao.StatusCode);
        Assert.Equal("Começo da história.\n\nO grupo conheceu Ruth.", atual!.HistoriaTroncal);
        Assert.Equal("A ponte range com o vento.", atual.Ambientacao);
    }

    [Fact]
    public async Task AcrescimoAlemDoLimiteNaoMudaNada()
    {
        var (mestre, campanha, _, propostas) = await GerarComSucessoAsync(Item("ambientacao", "", "Mais um parágrafo."));
        using var _ = mestre;
        var cheia = new string('a', Campanha.TamanhoMaximoAmbientacao - 5);
        await AlterarCampanhaAsync(mestre, campanha, ambientacao: cheia);

        using var aprovar = await AprovarAsync(mestre, campanha.Id, propostas[0]);

        Assert.Equal(HttpStatusCode.Conflict, aprovar.StatusCode);
        Assert.Equal(cheia, (await mestre.ObterCampanhaAsync(campanha.Id))!.Ambientacao);
        Assert.Single((await ListarAsync(mestre, campanha.Id))!);
    }

    [Fact]
    public async Task VersaoAntigaDa409()
    {
        var (mestre, campanha, _, propostas) = await GerarComSucessoAsync(Item("elemento", "Ruth", "Vigia a ponte."));
        using var _ = mestre;

        using var aprovar = await AprovarAsync(mestre, campanha.Id, propostas[0], versao: propostas[0].Versao + 1);

        Assert.Equal(HttpStatusCode.Conflict, aprovar.StatusCode);
        Assert.Empty((await mestre.ListarElementosAsync(campanha.Id))!);
    }

    [Fact]
    public async Task RecusadaSaiDaListaENaoPodeSerAprovada()
    {
        var (mestre, campanha, _, propostas) = await GerarComSucessoAsync(Item("elemento", "Ruth", "Vigia a ponte."));
        using var _ = mestre;

        using var recusar = await RecusarAsync(mestre, campanha.Id, propostas[0].Id);
        using var deNovo = await RecusarAsync(mestre, campanha.Id, propostas[0].Id);
        using var aprovar = await AprovarAsync(mestre, campanha.Id, propostas[0]);

        Assert.Equal(HttpStatusCode.NoContent, recusar.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, deNovo.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, aprovar.StatusCode);
        Assert.Empty((await ListarAsync(mestre, campanha.Id))!);
        Assert.Empty((await mestre.ListarElementosAsync(campanha.Id))!);
    }

    [Fact]
    public async Task ExcluirAConversaMantemAProposta()
    {
        var (mestre, campanha, conversa, _) = await GerarComSucessoAsync(Item("elemento", "Ruth", "Vigia a ponte."));
        using var _ = mestre;

        using var excluir = await mestre.Http.DeleteAsync(
            new Uri($"/api/campanhas/{campanha.Id}/conversas/{conversa.Id}", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.NoContent, excluir.StatusCode);
        Assert.Null(Assert.Single((await ListarAsync(mestre, campanha.Id))!).ConversaId);
    }

    [Fact]
    public async Task OutroMestreNaoGeraNaoVeENaoDecide()
    {
        var (dono, campanha, conversa, propostas) = await GerarComSucessoAsync(Item("elemento", "Ruth", "Vigia a ponte."));
        using var _ = dono;
        using var outro = await api.CriarMestreLogadoAsync();

        var (gerar, _) = await GerarAsync(outro, campanha.Id, conversa.Id);
        gerar.Dispose();
        using var listar = await outro.Http.GetAsync(new Uri($"/api/campanhas/{campanha.Id}/propostas", UriKind.Relative), Cancelamento);
        using var aprovar = await AprovarAsync(outro, campanha.Id, propostas[0]);
        using var recusar = await RecusarAsync(outro, campanha.Id, propostas[0].Id);

        Assert.Equal(HttpStatusCode.NotFound, gerar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, listar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, aprovar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, recusar.StatusCode);
        Assert.Single((await ListarAsync(dono, campanha.Id))!);
    }

    [Fact]
    public async Task PropostaSoEDecididaPelaSuaCampanha()
    {
        var (mestre, campanha, _, propostas) = await GerarComSucessoAsync(Item("elemento", "Ruth", "Vigia a ponte."));
        using var _ = mestre;
        var outraCampanha = await mestre.CriarCampanhaComSucessoAsync("Outra");

        using var aprovar = await AprovarAsync(mestre, outraCampanha.Id, propostas[0]);
        using var recusar = await RecusarAsync(mestre, outraCampanha.Id, propostas[0].Id);

        Assert.Equal(HttpStatusCode.NotFound, aprovar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, recusar.StatusCode);
        Assert.Empty((await mestre.ListarElementosAsync(outraCampanha.Id))!);
        Assert.Single((await ListarAsync(mestre, campanha.Id))!);
    }

    private static async Task AlterarCampanhaAsync(ClienteApi mestre, CampanhaResposta campanha, string? ambientacao = null, string? historia = null)
    {
        var atual = (await mestre.ObterCampanhaAsync(campanha.Id))!;
        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}",
            new AlteracaoDaCampanha
            {
                Nome = atual.Nome,
                Ambientacao = ambientacao ?? atual.Ambientacao,
                HistoriaTroncal = historia ?? atual.HistoriaTroncal,
                Versao = atual.Versao,
            },
            Cancelamento);
        resposta.EnsureSuccessStatusCode();
    }
}
