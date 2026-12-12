using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests.Campanhas;

[Collection(ColecaoApi.Nome)]
public sealed class ElementosTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ListaPorTipoENomeSemDiferenciarAcentosEMaiusculas()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.CriarElementoComSucessoAsync(campanha.Id, "Torre velha", TipoDeElemento.Local);
        await mestre.CriarElementoComSucessoAsync(campanha.Id, "zelador", TipoDeElemento.Pnj);
        await mestre.CriarElementoComSucessoAsync(campanha.Id, "Ágata", TipoDeElemento.Pnj);
        await mestre.CriarElementoComSucessoAsync(campanha.Id, "Bruno", TipoDeElemento.Pnj);

        var elementos = (await mestre.ListarElementosAsync(campanha.Id))!;

        Assert.Equal(["Ágata", "Bruno", "zelador", "Torre velha"], elementos.Select(e => e.Nome));
    }

    [Fact]
    public async Task CriaComOsCamposEPadraoPlanejado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();

        using var resposta = await mestre.CriarElementoAsync(campanha.Id, new DadosDoElemento
        {
            Tipo = TipoDeElemento.Faccao, Nome = "  Guarda da ponte  ", Descricao = "Linha 1\nLinha 2",
        });
        var criado = await resposta.Content.ReadFromJsonAsync<ElementoResposta>(ClienteApi.Json, Cancelamento);

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.Equal("Guarda da ponte", criado!.Nome);
        Assert.Equal(TipoDeElemento.Faccao, criado.Tipo);
        Assert.Equal("Linha 1\nLinha 2", criado.Descricao);
        Assert.Equal(SituacaoDoElemento.Planejado, criado.Situacao); // regra 8: planejado não é fato
    }

    [Fact]
    public async Task TipoVaiComoTextoNoJson()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.CriarElementoComSucessoAsync(campanha.Id, "Lobo cinzento", TipoDeElemento.Criatura);

        var json = await mestre.Http.GetStringAsync(new Uri($"/api/campanhas/{campanha.Id}/elementos", UriKind.Relative), Cancelamento);

        Assert.Contains("\"tipo\":\"Criatura\"", json, StringComparison.Ordinal);
        Assert.Contains("\"situacao\":\"Planejado\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AlteraEMarcaComoOcorrido()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var criado = await mestre.CriarElementoComSucessoAsync(campanha.Id, "Ponte");

        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/elementos/{criado.Id}",
            new AlteracaoDoElemento
            {
                Tipo = TipoDeElemento.Local, Nome = "Ponte caída", Descricao = "  ", Situacao = SituacaoDoElemento.Ocorrido, Versao = criado.Versao,
            },
            Cancelamento);
        var lido = Assert.Single((await mestre.ListarElementosAsync(campanha.Id))!);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Ponte caída", lido.Nome);
        Assert.Equal(TipoDeElemento.Local, lido.Tipo);
        Assert.Equal(SituacaoDoElemento.Ocorrido, lido.Situacao);
        Assert.Null(lido.Descricao);
        Assert.NotEqual(criado.Versao, lido.Versao);
    }

    [Fact]
    public async Task VersaoAntigaRecebe409()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var criado = await mestre.CriarElementoComSucessoAsync(campanha.Id);
        AlteracaoDoElemento Alteracao(string descricao) =>
            new() { Tipo = criado.Tipo, Nome = criado.Nome, Descricao = descricao, Versao = criado.Versao };

        using var primeira = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/elementos/{criado.Id}", Alteracao("Da primeira aba"), Cancelamento);
        using var segunda = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/elementos/{criado.Id}", Alteracao("Da segunda aba"), Cancelamento);

        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal("Da primeira aba", Assert.Single((await mestre.ListarElementosAsync(campanha.Id))!).Descricao);
    }

    [Fact]
    public async Task ElementoSoEAlteradoPelaSuaCampanha()
    {
        // Mesmo mestre, outra campanha: o id existe, mas não pertence a esta campanha.
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync("Campanha 1");
        var outraCampanha = await mestre.CriarCampanhaComSucessoAsync("Campanha 2");
        var elemento = await mestre.CriarElementoComSucessoAsync(campanha.Id, "Original");

        using var alterar = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{outraCampanha.Id}/elementos/{elemento.Id}",
            new AlteracaoDoElemento { Tipo = elemento.Tipo, Nome = "Trocado", Versao = elemento.Versao },
            Cancelamento);
        using var excluir = await mestre.Http.DeleteAsync(
            new Uri($"/api/campanhas/{outraCampanha.Id}/elementos/{elemento.Id}", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.NotFound, alterar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, excluir.StatusCode);
        Assert.Equal("Original", Assert.Single((await mestre.ListarElementosAsync(campanha.Id))!).Nome);
    }

    [Fact]
    public async Task OutroMestreNaoVeNaoCriaNaoAlteraENaoExclui()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var campanha = await dono.CriarCampanhaComSucessoAsync();
        var elemento = await dono.CriarElementoComSucessoAsync(campanha.Id, "Segredo do mestre");
        var base_ = $"/api/campanhas/{campanha.Id}/elementos";

        using var criar = await outro.CriarElementoAsync(campanha.Id, new DadosDoElemento { Nome = "Intruso" });
        using var alterar = await outro.Http.PutAsJsonAsync(
            $"{base_}/{elemento.Id}", new AlteracaoDoElemento { Nome = "Trocado", Versao = elemento.Versao }, Cancelamento);
        using var excluir = await outro.Http.DeleteAsync(new Uri($"{base_}/{elemento.Id}", UriKind.Relative), Cancelamento);

        Assert.Null(await outro.ListarElementosAsync(campanha.Id));
        Assert.All([criar, alterar, excluir], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal("Segredo do mestre", Assert.Single((await dono.ListarElementosAsync(campanha.Id))!).Nome);
    }

    [Fact]
    public async Task ExcluiOElemento()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var elemento = await mestre.CriarElementoComSucessoAsync(campanha.Id);

        using var excluir = await mestre.Http.DeleteAsync(
            new Uri($"/api/campanhas/{campanha.Id}/elementos/{elemento.Id}", UriKind.Relative), Cancelamento);
        using var deNovo = await mestre.Http.DeleteAsync(
            new Uri($"/api/campanhas/{campanha.Id}/elementos/{elemento.Id}", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.NoContent, excluir.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deNovo.StatusCode);
        Assert.Empty((await mestre.ListarElementosAsync(campanha.Id))!);
    }

    [Fact]
    public async Task ExcluirACampanhaExcluiOsElementos()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.CriarElementoComSucessoAsync(campanha.Id);

        (await mestre.Http.DeleteAsync(new Uri($"/api/campanhas/{campanha.Id}", UriKind.Relative), Cancelamento))
            .EnsureSuccessStatusCode();

        Assert.Equal(0, await api.ContarAsync(db => db.ElementosDaHistoria.Count(e => e.CampanhaId == campanha.Id)));
    }

    [Theory]
    [InlineData("""{"tipo":"Pnj","nome":"   "}""")]
    [InlineData("""{"tipo":"Dragao","nome":"Nome"}""")]
    [InlineData("""{"tipo":99,"nome":"Nome"}""")]
    [InlineData("""{"tipo":"Pnj","nome":"Nome","situacao":"Talvez"}""")]
    public async Task DadosInvalidosSaoRecusados(string corpo)
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();

        using var conteudo = new StringContent(corpo, System.Text.Encoding.UTF8, "application/json");
        using var resposta = await mestre.Http.PostAsync(
            new Uri($"/api/campanhas/{campanha.Id}/elementos", UriKind.Relative), conteudo, Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Empty((await mestre.ListarElementosAsync(campanha.Id))!);
    }

    [Fact]
    public async Task DescricaoLongaDemaisERecusada()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();

        using var resposta = await mestre.CriarElementoAsync(campanha.Id, new DadosDoElemento
        {
            Nome = "Elemento", Descricao = new string('a', ElementoDaHistoria.TamanhoMaximoDescricao + 1),
        });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task SemTokenCsrfERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        using var semCsrf = api.CriarClienteSemCsrf(mestre);

        using var resposta = await semCsrf.PostAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/elementos", new DadosDoElemento { Nome = "Elemento" }, Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Empty((await mestre.ListarElementosAsync(campanha.Id))!);
    }
}
