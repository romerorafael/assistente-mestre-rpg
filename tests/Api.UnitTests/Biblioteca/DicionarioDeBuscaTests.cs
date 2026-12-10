using AssistenteMestre.Api.Features.Biblioteca;

namespace AssistenteMestre.Api.UnitTests.Biblioteca;

public sealed class DicionarioDeBuscaTests
{
    [Theory]
    [InlineData("pt-BR", "portuguese")]
    [InlineData("pt", "portuguese")]
    [InlineData("EN-us", "english")]
    [InlineData("es", "spanish")]
    [InlineData("ja", "simple")]
    [InlineData("tlh", "simple")]
    public void EscolhePeloIdiomaPrincipal(string idioma, string esperado) =>
        Assert.Equal(esperado, DicionarioDeBusca.De(idioma));
}
