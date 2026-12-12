using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests.Encerramento;

/// <summary>Ficha de PNJ e criatura (decisões 7 e 8 da fatia 7): só o mestre escreve, fora da lista.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class FichaDoElementoTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    private static string Rota(Guid campanhaId, Guid elementoId) => $"/api/campanhas/{campanhaId}/elementos/{elementoId}";

    [Theory]
    [InlineData(TipoDeElemento.Pnj)]
    [InlineData(TipoDeElemento.Criatura)]
    public async Task GravaALeEAListaSoDizQueExiste(TipoDeElemento tipo)
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var elemento = await mestre.CriarElementoComSucessoAsync(campanha.Id, "Guarda", tipo);

        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, elemento.Id)}/ficha",
            new AlteracaoDaFicha { Ficha = "  Força 3\nVigor 2  ", Versao = elemento.Versao },
            Cancelamento);
        var gravado = await resposta.Content.ReadFromJsonAsync<ElementoResposta>(ClienteApi.Json, Cancelamento);
        var ficha = await mestre.Http.GetFromJsonAsync<FichaDoElemento>($"{Rota(campanha.Id, elemento.Id)}/ficha", ClienteApi.Json, Cancelamento);
        var json = await mestre.Http.GetStringAsync(new Uri($"/api/campanhas/{campanha.Id}/elementos", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.True(gravado!.TemFicha);
        Assert.Equal("Força 3\nVigor 2", ficha!.Ficha);
        Assert.Equal(gravado.Versao, ficha.Versao);
        Assert.Contains("\"temFicha\":true", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Vigor", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FichaEmBrancoApaga()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var elemento = await GravarFichaAsync(mestre, campanha.Id, "Força 3");

        using var apagar = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, elemento.Id)}/ficha", new AlteracaoDaFicha { Ficha = " ", Versao = elemento.Versao }, Cancelamento);

        Assert.Equal(HttpStatusCode.OK, apagar.StatusCode);
        Assert.False(Assert.Single((await mestre.ListarElementosAsync(campanha.Id))!).TemFicha);
    }

    [Theory]
    [InlineData(TipoDeElemento.Local)]
    [InlineData(TipoDeElemento.Faccao)]
    [InlineData(TipoDeElemento.Trama)]
    [InlineData(TipoDeElemento.Outro)]
    public async Task OutrosTiposNaoTemFicha(TipoDeElemento tipo)
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var elemento = await mestre.CriarElementoComSucessoAsync(campanha.Id, "Lugar", tipo);

        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, elemento.Id)}/ficha", new AlteracaoDaFicha { Ficha = "Força 3", Versao = elemento.Versao }, Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.False(Assert.Single((await mestre.ListarElementosAsync(campanha.Id))!).TemFicha);
    }

    [Fact]
    public async Task MudarParaTipoSemFichaERecusadoEnquantoHaFicha()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var elemento = await GravarFichaAsync(mestre, campanha.Id, "Força 3");

        using var paraLocal = await mestre.Http.PutAsJsonAsync(
            Rota(campanha.Id, elemento.Id),
            new AlteracaoDoElemento { Tipo = TipoDeElemento.Local, Nome = elemento.Nome, Versao = elemento.Versao },
            Cancelamento);
        using var paraCriatura = await mestre.Http.PutAsJsonAsync(
            Rota(campanha.Id, elemento.Id),
            new AlteracaoDoElemento { Tipo = TipoDeElemento.Criatura, Nome = elemento.Nome, Versao = elemento.Versao },
            Cancelamento);
        var lido = Assert.Single((await mestre.ListarElementosAsync(campanha.Id))!);

        Assert.Equal(HttpStatusCode.BadRequest, paraLocal.StatusCode);
        Assert.Equal(HttpStatusCode.OK, paraCriatura.StatusCode);
        Assert.Equal(TipoDeElemento.Criatura, lido.Tipo);
        Assert.True(lido.TemFicha);
    }

    [Fact]
    public async Task AlterarOElementoNaoApagaAFicha()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var elemento = await GravarFichaAsync(mestre, campanha.Id, "Força 3");

        using var alterar = await mestre.Http.PutAsJsonAsync(
            Rota(campanha.Id, elemento.Id),
            new AlteracaoDoElemento { Tipo = elemento.Tipo, Nome = "Guarda ferido", Descricao = "Ferido", Versao = elemento.Versao },
            Cancelamento);
        var ficha = await mestre.Http.GetFromJsonAsync<FichaDoElemento>($"{Rota(campanha.Id, elemento.Id)}/ficha", ClienteApi.Json, Cancelamento);

        Assert.Equal(HttpStatusCode.OK, alterar.StatusCode);
        Assert.Equal("Força 3", ficha!.Ficha);
    }

    [Fact]
    public async Task VersaoAntigaRecebe409()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var elemento = await mestre.CriarElementoComSucessoAsync(campanha.Id, "Guarda");
        await GravarFichaAsync(mestre, campanha.Id, "Da primeira aba", elemento);

        using var segunda = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, elemento.Id)}/ficha", new AlteracaoDaFicha { Ficha = "Da segunda aba", Versao = elemento.Versao }, Cancelamento);
        var ficha = await mestre.Http.GetFromJsonAsync<FichaDoElemento>($"{Rota(campanha.Id, elemento.Id)}/ficha", ClienteApi.Json, Cancelamento);

        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal("Da primeira aba", ficha!.Ficha);
    }

    [Fact]
    public async Task FichaLongaDemaisERecusada()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var elemento = await mestre.CriarElementoComSucessoAsync(campanha.Id, "Guarda");

        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, elemento.Id)}/ficha",
            new AlteracaoDaFicha { Ficha = new string('a', ElementoDaHistoria.TamanhoMaximoFicha + 1), Versao = elemento.Versao },
            Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task FichaSoEUsadaPelaSuaCampanha()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync("Campanha 1");
        var outra = await mestre.CriarCampanhaComSucessoAsync("Campanha 2");
        var elemento = await GravarFichaAsync(mestre, campanha.Id, "Original");

        using var ler = await mestre.Http.GetAsync(new Uri($"{Rota(outra.Id, elemento.Id)}/ficha", UriKind.Relative), Cancelamento);
        using var gravar = await mestre.Http.PutAsJsonAsync(
            $"{Rota(outra.Id, elemento.Id)}/ficha", new AlteracaoDaFicha { Ficha = "Trocada", Versao = elemento.Versao }, Cancelamento);

        Assert.Equal(HttpStatusCode.NotFound, ler.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gravar.StatusCode);
    }

    [Fact]
    public async Task OutroMestreNaoLeNemGrava()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var campanha = await dono.CriarCampanhaComSucessoAsync();
        var elemento = await GravarFichaAsync(dono, campanha.Id, "Segredo do mestre");

        using var ler = await outro.Http.GetAsync(new Uri($"{Rota(campanha.Id, elemento.Id)}/ficha", UriKind.Relative), Cancelamento);
        using var gravar = await outro.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, elemento.Id)}/ficha", new AlteracaoDaFicha { Ficha = "Trocada", Versao = elemento.Versao }, Cancelamento);
        var ficha = await dono.Http.GetFromJsonAsync<FichaDoElemento>($"{Rota(campanha.Id, elemento.Id)}/ficha", ClienteApi.Json, Cancelamento);

        Assert.Equal(HttpStatusCode.NotFound, ler.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gravar.StatusCode);
        Assert.Equal("Segredo do mestre", ficha!.Ficha);
    }

    private static async Task<ElementoResposta> GravarFichaAsync(
        ClienteApi mestre, Guid campanhaId, string ficha, ElementoResposta? elemento = null)
    {
        elemento ??= await mestre.CriarElementoComSucessoAsync(campanhaId, "Guarda");
        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanhaId, elemento.Id)}/ficha", new AlteracaoDaFicha { Ficha = ficha, Versao = elemento.Versao }, Cancelamento);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<ElementoResposta>(ClienteApi.Json, Cancelamento))!;
    }
}
