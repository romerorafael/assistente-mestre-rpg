using System.Net;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests;

/// <summary>A API serve o Angular compilado (wwwroot) no uso real.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class FrontEndTests(ApiFactory api)
{
    [Fact]
    public async Task ArquivoEstaticoEhServidoComoArquivoENaoComoIndex()
    {
        using var cliente = api.CriarCliente();

        using var resposta = await cliente.Http.GetAsync(new Uri("/main.js", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("text/javascript", resposta.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/entrar")]
    [InlineData("/cadastro?convite=abc")]
    public async Task RotasDoAngularDevolvemOIndex(string caminho)
    {
        using var cliente = api.CriarCliente();

        var html = await cliente.Http.GetStringAsync(new Uri(caminho, UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("<p>index</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RotaDaApiInexistenteDevolve404EmVezDoIndex()
    {
        using var cliente = api.CriarCliente();

        using var resposta = await cliente.Http.GetAsync(new Uri("/api/nao-existe", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }
}
