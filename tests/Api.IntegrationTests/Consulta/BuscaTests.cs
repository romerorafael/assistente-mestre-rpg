using System.Net;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using AssistenteMestre.Api.Testes;

namespace AssistenteMestre.Api.IntegrationTests.Consulta;

/// <summary>Busca híbrida no PostgreSQL real, com a IA falsa gerando os vetores.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class BuscaTests(ApiFactory api)
{
    [Fact]
    public async Task AchaOTrechoCertoComLivroEPaginaDoBanco()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var livro = await mestre.EnviarLivroProntoAsync(PdfDeTeste.Criar(
            "Mapas e viagens pelas estradas do norte.",
            null,
            "O ritual de purificacao limpa a lamina corrompida."), titulo: "Livro das regras");

        var trechos = await mestre.BuscarTrechosComSucessoAsync("qual ritual limpa uma lamina corrompida?");

        var primeiro = trechos[0];
        Assert.Equal(livro.Id, primeiro.LivroId);
        Assert.Equal("Livro das regras", primeiro.Livro);
        Assert.Equal(3, primeiro.Pagina);
        Assert.Contains("ritual de purificacao", primeiro.Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BuscaPorPalavrasUsaODicionarioDoIdioma()
    {
        // A IA falsa só aproxima palavras idênticas. "rituals" e "purifying" só batem com
        // "ritual" e "purifies" pelo dicionário english do PostgreSQL, que reduz à raiz.
        using var mestre = await api.CriarMestreLogadoAsync();
        await mestre.EnviarLivroProntoAsync(
            PdfDeTeste.Criar("Maps and journeys across the northern roads.", "The ritual purifies a tainted weapon."),
            idioma: "en");

        var trechos = await mestre.BuscarTrechosComSucessoAsync("purifying rituals");

        Assert.Equal(2, trechos[0].Pagina);
    }

    [Fact]
    public async Task NuncaTrazTrechoDeOutroMestre()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        await dono.EnviarLivroProntoAsync(PdfDeTeste.Criar("Segredo do mestre: o dragao dorme sob a ponte velha."));
        await outro.EnviarLivroProntoAsync(PdfDeTeste.Criar("Mapas e viagens pelas estradas do norte."));

        var doOutro = await outro.BuscarTrechosComSucessoAsync("onde dorme o dragao sob a ponte?");

        Assert.DoesNotContain(doOutro, t => t.Texto.Contains("dragao", StringComparison.Ordinal));
    }

    [Fact]
    public async Task MestreSemLivrosRecebeListaVazia()
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        Assert.Empty(await mestre.BuscarTrechosComSucessoAsync("qualquer pergunta"));
    }

    [Fact]
    public async Task LimitaAQuantidadeEDesempataPelaPagina()
    {
        // Oito páginas iguais: empate total. O desempate fixo devolve as 6 primeiras, em ordem.
        using var mestre = await api.CriarMestreLogadoAsync();
        var paginas = Enumerable.Repeat<string?>("Regra igual: a criatura ganha um ponto de acao.", 8).ToArray();
        await mestre.EnviarLivroProntoAsync(PdfDeTeste.Criar(paginas));

        var primeira = await mestre.BuscarTrechosComSucessoAsync("ponto de acao da criatura");
        var segunda = await mestre.BuscarTrechosComSucessoAsync("ponto de acao da criatura");

        Assert.Equal([1, 2, 3, 4, 5, 6], primeira.Select(t => t.Pagina));
        Assert.Equal(primeira, segunda);
    }

    [Fact]
    public async Task ComAIaDesligadaResponde503()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        api.Vetores.Disponivel = false;
        try
        {
            using var resposta = await mestre.BuscarTrechosAsync("qualquer pergunta");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        }
        finally
        {
            api.Vetores.Disponivel = true;
        }
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("")]
    public async Task PerguntaVaziaERecusada(string pergunta)
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        using var resposta = await mestre.BuscarTrechosAsync(pergunta);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task PerguntaLongaDemaisERecusada()
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        using var resposta = await mestre.BuscarTrechosAsync(new string('a', 1001));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task SemLoginRecebe401()
    {
        using var anonimo = api.CriarCliente();
        await anonimo.PrepararCsrfAsync();

        using var resposta = await anonimo.BuscarTrechosAsync("qualquer pergunta");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }
}
