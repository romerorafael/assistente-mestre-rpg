using System.Text;
using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Testes;

namespace AssistenteMestre.Api.UnitTests.Biblioteca;

public sealed class ExtratorDePdfTests
{
    [Fact]
    public void ExtraiOTextoDeCadaPaginaComONumeroDoPdf()
    {
        var pdf = PdfDeTeste.Criar("Primeira pagina com texto suficiente.", "Segunda pagina com outro texto qualquer.");

        var paginas = ExtratorDePdf.Extrair(new MemoryStream(pdf), TestContext.Current.CancellationToken);

        Assert.Equal([1, 2], paginas.Select(p => p.Numero));
        Assert.Contains("Primeira pagina", paginas[0].Texto, StringComparison.Ordinal);
        Assert.Contains("Segunda pagina", paginas[1].Texto, StringComparison.Ordinal);
        Assert.All(paginas, p => Assert.True(p.TemTexto));
    }

    [Fact]
    public void PaginaSemTextoOuSoComONumeroFicaMarcada()
    {
        var pdf = PdfDeTeste.Criar(null, "141", PdfDeTeste.TextoPadrao);

        var paginas = ExtratorDePdf.Extrair(new MemoryStream(pdf), TestContext.Current.CancellationToken);

        Assert.Equal([false, false, true], paginas.Select(p => p.TemTexto));
    }

    [Theory]
    [InlineData("uma frase com vinte letras", true)]
    [InlineData("dezenove letras aqu", false)]
    [InlineData("1234567890 1234567890 1234567890", false)]
    public void TemTextoContaSoLetras(string texto, bool esperado) =>
        Assert.Equal(esperado, ExtratorDePdf.TemTexto(texto));

    [Fact]
    public void LimparTiraCaracteresDeControleEPadronizaQuebras()
    {
        Assert.Equal("a\nb\nc\td", ExtratorDePdf.Limpar("  a\r\nb\rc\td\0\u0007  "));
    }

    [Fact]
    public void ArquivoQueNaoEPdfGeraErroLegivel()
    {
        var falso = Encoding.ASCII.GetBytes("%PDF-1.7\nisto não é um PDF de verdade");

        var erro = Assert.Throws<PdfInvalidoException>(() => ExtratorDePdf.Extrair(new MemoryStream(falso), TestContext.Current.CancellationToken));

        Assert.Equal("O arquivo não pôde ser lido como PDF.", erro.Message);
    }
}
