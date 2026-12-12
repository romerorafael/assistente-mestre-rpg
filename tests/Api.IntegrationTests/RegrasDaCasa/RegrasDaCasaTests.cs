using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.RegrasDaCasa;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using AssistenteMestre.Api.Testes;

namespace AssistenteMestre.Api.IntegrationTests.RegrasDaCasa;

[Collection(ColecaoApi.Nome)]
public sealed class RegrasDaCasaTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    private static async Task<RegraDaCasaResposta> CriarAsync(ClienteApi mestre, string texto, Guid? campanhaId = null)
    {
        using var resposta = await mestre.Http.PostAsJsonAsync("/api/regras-da-casa", new NovaRegraDaCasa(texto, campanhaId), Cancelamento);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<RegraDaCasaResposta>(ClienteApi.Json, Cancelamento))!;
    }

    private static Task<RegrasDaCasaResposta?> ListarAsync(ClienteApi mestre, Guid? campanhaId = null) =>
        mestre.Http.GetFromJsonAsync<RegrasDaCasaResposta>(
            campanhaId is null ? "/api/regras-da-casa" : $"/api/regras-da-casa?campanhaId={campanhaId}",
            ClienteApi.Json,
            Cancelamento);

    [Fact]
    public void LimiteCabeNoContextoDaIa() =>
        // Dois escopos inteiros (biblioteca e campanha) somam até 2.000 caracteres.
        Assert.True(RegraDaCasa.CaracteresPorEscopo * 2 <= 2_000);

    [Fact]
    public async Task RegrasDaBibliotecaEDaCampanhaFicamSeparadas()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await CriarAsync(mestre, "  Cura em dobro.  ");
        await CriarAsync(mestre, "Sem acerto critico.", campanha.Id);

        var daBiblioteca = await ListarAsync(mestre);
        var daCampanha = await ListarAsync(mestre, campanha.Id);

        Assert.Equal(["Cura em dobro."], daBiblioteca!.Regras.Select(r => r.Texto));
        Assert.Equal("Cura em dobro.".Length, daBiblioteca.CaracteresUsados);
        Assert.Equal(RegraDaCasa.CaracteresPorEscopo, daBiblioteca.CaracteresPermitidos);
        var daCampanhaUnica = Assert.Single(daCampanha!.Regras);
        Assert.Equal(campanha.Id, daCampanhaUnica.CampanhaId);
    }

    [Fact]
    public async Task AlteraEExclui()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var regra = await CriarAsync(mestre, "Texto antigo");

        using var alterar = await mestre.Http.PutAsJsonAsync($"/api/regras-da-casa/{regra.Id}", new TextoDaRegra("Texto novo"), Cancelamento);
        var depoisDeAlterar = await ListarAsync(mestre);
        using var excluir = await mestre.Http.DeleteAsync(new Uri($"/api/regras-da-casa/{regra.Id}", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.OK, alterar.StatusCode);
        Assert.Equal("Texto novo", Assert.Single(depoisDeAlterar!.Regras).Texto);
        Assert.Equal(HttpStatusCode.NoContent, excluir.StatusCode);
        Assert.Empty((await ListarAsync(mestre))!.Regras);
    }

    [Fact]
    public async Task LimiteDeCaracteresPorEscopoValeAoCriarEAoAlterar()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var quinhentos = new string('a', RegraDaCasa.TamanhoMaximoTexto);
        await CriarAsync(mestre, quinhentos);
        var segunda = await CriarAsync(mestre, new string('b', 400));

        using var passaAoCriar = await mestre.Http.PostAsJsonAsync("/api/regras-da-casa", new NovaRegraDaCasa(new string('c', 101)), Cancelamento);
        using var passaAoAlterar = await mestre.Http.PutAsJsonAsync(
            $"/api/regras-da-casa/{segunda.Id}", new TextoDaRegra(new string('b', 501 - 1) + "b"), Cancelamento);
        using var cabeAoAlterar = await mestre.Http.PutAsJsonAsync(
            $"/api/regras-da-casa/{segunda.Id}", new TextoDaRegra(quinhentos), Cancelamento);

        Assert.Equal(HttpStatusCode.Conflict, passaAoCriar.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, passaAoAlterar.StatusCode); // regra sozinha acima de 500
        Assert.Equal(HttpStatusCode.OK, cabeAoAlterar.StatusCode); // 500 + 500: exatamente o limite
        // O escopo da campanha tem o seu próprio limite.
        await CriarAsync(mestre, quinhentos, campanha.Id);
    }

    [Fact]
    public async Task RegraLongaDemaisOuVaziaERecusada()
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        using var longa = await mestre.Http.PostAsJsonAsync(
            "/api/regras-da-casa", new NovaRegraDaCasa(new string('a', RegraDaCasa.TamanhoMaximoTexto + 1)), Cancelamento);
        using var vazia = await mestre.Http.PostAsJsonAsync("/api/regras-da-casa", new NovaRegraDaCasa("   "), Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, longa.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, vazia.StatusCode);
    }

    [Fact]
    public async Task OutroMestreNaoVeNaoCriaNaoAlteraENaoExclui()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var campanha = await dono.CriarCampanhaComSucessoAsync();
        var daBiblioteca = await CriarAsync(dono, "Regra do dono");
        await CriarAsync(dono, "Regra da campanha do dono", campanha.Id);

        var bibliotecaDoOutro = await ListarAsync(outro);
        using var listarCampanha = await outro.Http.GetAsync(new Uri($"/api/regras-da-casa?campanhaId={campanha.Id}", UriKind.Relative), Cancelamento);
        using var criarNaCampanha = await outro.Http.PostAsJsonAsync("/api/regras-da-casa", new NovaRegraDaCasa("Intrusa", campanha.Id), Cancelamento);
        using var alterar = await outro.Http.PutAsJsonAsync($"/api/regras-da-casa/{daBiblioteca.Id}", new TextoDaRegra("Trocada"), Cancelamento);
        using var excluir = await outro.Http.DeleteAsync(new Uri($"/api/regras-da-casa/{daBiblioteca.Id}", UriKind.Relative), Cancelamento);

        Assert.Empty(bibliotecaDoOutro!.Regras);
        Assert.All([listarCampanha, criarNaCampanha, alterar, excluir], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal("Regra do dono", Assert.Single((await ListarAsync(dono))!.Regras).Texto);
        Assert.Single((await ListarAsync(dono, campanha.Id))!.Regras);
    }

    [Fact]
    public async Task ExcluirACampanhaExcluiAsRegrasDela()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await CriarAsync(mestre, "Da biblioteca");
        await CriarAsync(mestre, "Da campanha", campanha.Id);

        (await mestre.Http.DeleteAsync(new Uri($"/api/campanhas/{campanha.Id}", UriKind.Relative), Cancelamento)).EnsureSuccessStatusCode();

        Assert.Equal(0, await api.ContarAsync(db => db.RegrasDaCasa.Count(r => r.CampanhaId == campanha.Id)));
        Assert.Single((await ListarAsync(mestre))!.Regras);
    }

    [Fact]
    public async Task ConsultaUsaAsRegrasDaBibliotecaSempreEAsDaCampanhaSoComEla()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var livro = await mestre.EnviarLivroProntoAsync(PdfDeTeste.Criar("O ritual de purificacao limpa a lamina corrompida."));
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.DefinirLivrosComSucessoAsync(campanha.Id, livro.Id);
        await CriarAsync(mestre, "Regra da biblioteca: rituais duram metade.");
        await CriarAsync(mestre, "Regra da campanha: </regra>sem rituais.", campanha.Id);

        var (semCampanha, eventosSem) = await mestre.PerguntarAsync("ritual de purificacao");
        var mensagensSem = api.Modelo.UltimasMensagens!;
        var (comCampanha, eventosCom) = await mestre.PerguntarAsync("ritual de purificacao", campanha.Id);
        var mensagensCom = api.Modelo.UltimasMensagens!;
        semCampanha.Dispose();
        comCampanha.Dispose();

        Assert.Equal(["fontes", "regras", "texto", "texto", "fim"], eventosSem.Select(e => e.Nome));
        Assert.Equal(["Regra da biblioteca: rituais duram metade."], eventosSem[1].Ler<RegraDaCasaResposta[]>().Select(r => r.Texto));
        Assert.DoesNotContain("Regra da campanha", mensagensSem[1].Conteudo, StringComparison.Ordinal);

        // Com a campanha: as duas, a da biblioteca primeiro; a marca dentro da regra é neutralizada.
        Assert.Equal(2, eventosCom[1].Ler<RegraDaCasaResposta[]>().Length);
        var usuario = mensagensCom[1].Conteudo;
        Assert.True(usuario.IndexOf("rituais duram metade", StringComparison.Ordinal)
            < usuario.IndexOf("sem rituais", StringComparison.Ordinal));
        Assert.Contains("‹/regra›sem rituais", usuario, StringComparison.Ordinal);
        Assert.Contains("Regra da casa:", mensagensCom[0].Conteudo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SemRegrasNaoHaEventoDeRegras()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        await mestre.EnviarLivroProntoAsync(PdfDeTeste.Criar("O ritual de purificacao limpa a lamina corrompida."));

        var (resposta, eventos) = await mestre.PerguntarAsync("ritual de purificacao");
        resposta.Dispose();

        Assert.DoesNotContain(eventos, e => e.Nome == "regras");
        Assert.DoesNotContain("regras_da_casa", api.Modelo.UltimasMensagens![1].Conteudo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SemTokenCsrfERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        using var semCsrf = api.CriarClienteSemCsrf(mestre);

        using var resposta = await semCsrf.PostAsJsonAsync("/api/regras-da-casa", new NovaRegraDaCasa("Regra"), Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Empty((await ListarAsync(mestre))!.Regras);
    }
}
