using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Consulta;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using AssistenteMestre.Api.Testes;

namespace AssistenteMestre.Api.IntegrationTests.Campanhas;

[Collection(ColecaoApi.Nome)]
public sealed class CampanhasTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CriaAlteraEListaACampanha()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var criada = await mestre.CriarCampanhaComSucessoAsync("Cronicas do vale", sistema: "Sistema A");

        var alteracao = new AlteracaoDaCampanha
        {
            Nome = "  Cronicas do vale  ",
            Sistema = "Sistema A",
            Edicao = "   ",
            Ambientacao = "Uma cidade grande, nos dias de hoje.",
            HistoriaTroncal = "Um culto quer abrir um portal.",
            Anotacoes = "O grupo desconfia do padre.",
            Versao = criada.Versao,
        };
        using var resposta = await mestre.Http.PutAsJsonAsync($"/api/campanhas/{criada.Id}", alteracao, Cancelamento);
        var alterada = await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CampanhaResposta>(ClienteApi.Json, Cancelamento);
        var lista = await mestre.Http.GetFromJsonAsync<CampanhaResumo[]>("/api/campanhas", ClienteApi.Json, Cancelamento);

        Assert.Equal("Cronicas do vale", alterada!.Nome);
        Assert.Null(alterada.Edicao); // só espaços vira vazio
        Assert.Equal("O grupo desconfia do padre.", alterada.Anotacoes);
        Assert.NotEqual(criada.Versao, alterada.Versao);
        var resumo = Assert.Single(lista!);
        Assert.Equal(criada.Id, resumo.Id);
        Assert.Equal(0, resumo.QuantidadeDeLivros);
    }

    [Fact]
    public async Task VersaoAntigaRecebe409ENaoApagaOTextoSalvo()
    {
        // Duas abas abriram a mesma versão. A primeira salva; a segunda, com a versão antiga, é recusada.
        using var mestre = await api.CriarMestreLogadoAsync();
        var criada = await mestre.CriarCampanhaComSucessoAsync();

        using var primeira = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{criada.Id}",
            new AlteracaoDaCampanha { Nome = criada.Nome, Anotacoes = "Texto da primeira aba", Versao = criada.Versao },
            Cancelamento);
        using var segunda = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{criada.Id}",
            new AlteracaoDaCampanha { Nome = criada.Nome, Anotacoes = "Texto da segunda aba", Versao = criada.Versao },
            Cancelamento);

        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal("Texto da primeira aba", (await mestre.ObterCampanhaAsync(criada.Id))!.Anotacoes);
    }

    [Fact]
    public async Task NomeObrigatorioETextoLongoDemaisSaoRecusados()
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        using var semNome = await mestre.CriarCampanhaAsync(new DadosDaCampanha { Nome = "  " });
        using var longo = await mestre.CriarCampanhaAsync(
            new DadosDaCampanha { Nome = "Campanha", Anotacoes = new string('a', Campanha.TamanhoMaximoAnotacoes + 1) });

        Assert.Equal(HttpStatusCode.BadRequest, semNome.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longo.StatusCode);
    }

    [Fact]
    public async Task DefineOsLivrosEAvisaQuandoAsEdicoesMisturam()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var livroA = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao), titulo: "Livro A");
        var livroB = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao), titulo: "Livro B");
        // O cliente de teste envia todo livro com o sistema "Sistema aberto".
        var campanha = await mestre.CriarCampanhaComSucessoAsync(sistema: "Outro sistema");

        var comDois = await mestre.DefinirLivrosComSucessoAsync(campanha.Id, livroA.Id, livroB.Id, livroA.Id);
        var comUm = await mestre.DefinirLivrosComSucessoAsync(campanha.Id, livroB.Id);

        Assert.Equal(["Livro A", "Livro B"], comDois.Livros.Select(l => l.Titulo));
        var alerta = Assert.Single(comDois.Alertas);
        Assert.Equal(CampoDaEdicao.Sistema, alerta.Campo);
        Assert.Equal(["Outro sistema", "Sistema aberto"], alerta.Valores);
        Assert.Equal([livroB.Id], comUm.Livros.Select(l => l.Id));
    }

    [Fact]
    public async Task LivroDeOutroMestreNaoEntraNaCampanha()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var livroDoOutro = await outro.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        var campanha = await dono.CriarCampanhaComSucessoAsync();

        using var resposta = await dono.DefinirLivrosAsync(campanha.Id, livroDoOutro.Id);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Empty((await dono.ObterCampanhaAsync(campanha.Id))!.Livros);
    }

    [Fact]
    public async Task OutroMestreNaoVeNaoAlteraENaoExclui()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var livroDoOutro = await outro.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        var campanha = await dono.CriarCampanhaComSucessoAsync("Campanha secreta");

        var lista = await outro.Http.GetFromJsonAsync<CampanhaResumo[]>("/api/campanhas", ClienteApi.Json, Cancelamento);
        using var alterar = await outro.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}",
            new AlteracaoDaCampanha { Nome = "Invadida", Versao = campanha.Versao },
            Cancelamento);
        using var livros = await outro.DefinirLivrosAsync(campanha.Id, livroDoOutro.Id);
        using var excluir = await outro.Http.DeleteAsync(new Uri($"/api/campanhas/{campanha.Id}", UriKind.Relative), Cancelamento);

        Assert.Empty(lista!);
        Assert.Null(await outro.ObterCampanhaAsync(campanha.Id));
        Assert.Equal(HttpStatusCode.NotFound, alterar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, livros.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, excluir.StatusCode);
        var intacta = (await dono.ObterCampanhaAsync(campanha.Id))!;
        Assert.Equal("Campanha secreta", intacta.Nome);
        Assert.Empty(intacta.Livros);
    }

    [Fact]
    public async Task ExcluirACampanhaMantemOsLivros()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var livro = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.DefinirLivrosComSucessoAsync(campanha.Id, livro.Id);

        using var resposta = await mestre.Http.DeleteAsync(new Uri($"/api/campanhas/{campanha.Id}", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        Assert.Null(await mestre.ObterCampanhaAsync(campanha.Id));
        Assert.NotNull(await mestre.ObterLivroAsync(livro.Id));
    }

    [Fact]
    public async Task ExcluirOLivroOTiraDaCampanha()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var livro = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.DefinirLivrosComSucessoAsync(campanha.Id, livro.Id);

        (await mestre.Http.DeleteAsync(new Uri($"/api/livros/{livro.Id}", UriKind.Relative), Cancelamento)).EnsureSuccessStatusCode();

        Assert.Empty((await mestre.ObterCampanhaAsync(campanha.Id))!.Livros);
    }

    [Fact]
    public async Task ConsultaComCampanhaSoBuscaNosLivrosDela()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var daCampanha = await mestre.EnviarLivroProntoAsync(
            PdfDeTeste.Criar("Mapas e viagens pelas estradas do norte."), titulo: "Livro da campanha");
        await mestre.EnviarLivroProntoAsync(
            PdfDeTeste.Criar("O ritual de purificacao limpa a lamina corrompida."), titulo: "Livro de fora");
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.DefinirLivrosComSucessoAsync(campanha.Id, daCampanha.Id);

        var semCampanha = await mestre.BuscarTrechosComSucessoAsync("ritual de purificacao da lamina");
        var comCampanha = await mestre.BuscarTrechosComSucessoAsync("ritual de purificacao da lamina", campanha.Id);

        Assert.Contains(semCampanha, t => t.Livro == "Livro de fora");
        Assert.NotEmpty(comCampanha);
        Assert.All(comCampanha, t => Assert.Equal(daCampanha.Id, t.LivroId));
    }

    [Fact]
    public async Task ConsultaComCampanhaDeOutroMestreRecebe404()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var campanha = await dono.CriarCampanhaComSucessoAsync();

        using var trechos = await outro.BuscarTrechosAsync("pergunta", campanha.Id);
        var (resposta, eventos) = await outro.PerguntarAsync("pergunta", campanha.Id);

        Assert.Equal(HttpStatusCode.NotFound, trechos.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Empty(eventos);
        resposta.Dispose();
    }

    [Fact]
    public async Task CampanhaSemLivrosAvisaSemChamarAIa()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        await mestre.EnviarLivroProntoAsync(PdfDeTeste.Criar("O ritual de purificacao limpa a lamina corrompida."));
        var campanha = await mestre.CriarCampanhaComSucessoAsync();

        var (resposta, eventos) = await mestre.PerguntarAsync("ritual de purificacao", campanha.Id);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(["fontes", "aviso", "texto", "fim"], eventos.Select(e => e.Nome));
        Assert.Empty(eventos[0].Ler<FonteDaResposta[]>());
        Assert.Contains("não tem livros", eventos[1].Ler<string>(), StringComparison.Ordinal);
        Assert.Equal(ConsultaEndpoints.SemFontes, eventos[2].Ler<string>());
        resposta.Dispose();
    }

    [Fact]
    public async Task SemTokenCsrfERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        using var semCsrf = api.CriarClienteSemCsrf(mestre);

        using var resposta = await semCsrf.PostAsJsonAsync("/api/campanhas", new DadosDaCampanha { Nome = "Campanha" }, Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var lista = await mestre.Http.GetFromJsonAsync<CampanhaResumo[]>("/api/campanhas", ClienteApi.Json, Cancelamento);
        Assert.Empty(lista!);
    }

    [Fact]
    public async Task SemLoginRecebe401()
    {
        using var anonimo = api.CriarCliente();

        using var resposta = await anonimo.Http.GetAsync(new Uri("/api/campanhas", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }
}
