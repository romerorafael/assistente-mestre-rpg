using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Testes;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace AssistenteMestre.Api.UnitTests.Biblioteca;

public sealed class LeituraPorOcrTests
{
    private const string TextoDaPagina = "Regra lida por OCR: a criatura recupera um ponto por turno.";

    private readonly LeitorDeImagemFalso _leitor = new();
    private readonly List<(int Feitas, int Total)> _progresso = [];

    private async Task<ResultadoDoOcr> LerAsync(byte[] pdf, string idioma = "pt-BR")
    {
        var paginas = ExtratorDePdf.Extrair(new MemoryStream(pdf), TestContext.Current.CancellationToken);
        return await new LeituraPorOcr(_leitor).LerAsync(
            () => new MemoryStream(pdf),
            paginas,
            idioma,
            (feitas, total) =>
            {
                _progresso.Add((feitas, total));
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken);
    }

    /// <summary>Página com texto, página escaneada e página com só uma ilustração pequena.</summary>
    private static byte[] LivroMisto()
    {
        var construtor = new PdfDocumentBuilder();
        var fonte = construtor.AddStandard14Font(Standard14Font.Helvetica);
        construtor.AddPage(PageSize.A4).AddText(PdfDeTeste.TextoPadrao, 11, new PdfPoint(50, 780), fonte);
        var escaneada = construtor.AddPage(PageSize.A4);
        escaneada.AddJpeg(EscaneadoDeTeste.Jpeg(TextoDaPagina), new PdfRectangle(0, 0, escaneada.PageSize.Width, escaneada.PageSize.Height));
        construtor.AddPage(PageSize.A4).AddJpeg(EscaneadoDeTeste.Jpeg("ilustracao"), new PdfRectangle(50, 50, 150, 150));
        return construtor.Build();
    }

    [Fact]
    public async Task SoAsPaginasSemTextoComImagemGrandeVaoAoOcr()
    {
        var resultado = await LerAsync(LivroMisto());

        Assert.Equal(1, _leitor.Chamadas); // nem a página com texto nem a ilustração
        Assert.Equal("pt-BR", _leitor.UltimoIdioma);
        Assert.Equal([false, true, false], resultado.Paginas.Select(p => p.LidaPorOcr));
        Assert.Equal([true, true, false], resultado.Paginas.Select(p => p.TemTexto));
        Assert.Equal(TextoDaPagina, resultado.Paginas[1].Texto);
        Assert.Equal((1, 1), (resultado.Tentadas, resultado.Lidas));
        Assert.Null(resultado.Aviso);
        Assert.Equal([(1, 2)], _progresso); // 2 páginas sem texto; a ilustração não conta como tentada
    }

    [Fact]
    public async Task OcrQueNaoAchaLetrasDeixaAPaginaSemTexto()
    {
        var resultado = await LerAsync(EscaneadoDeTeste.Criar("12 34", TextoDaPagina));

        Assert.Equal([false, true], resultado.Paginas.Select(p => p.TemTexto));
        Assert.Equal((2, 1), (resultado.Tentadas, resultado.Lidas));
    }

    [Fact]
    public async Task ImagemQueNaoEJpegVaiComoPng()
    {
        var resultado = await LerAsync(EscaneadoDeTeste.ComPng());

        Assert.Equal(LeitorDeImagemFalso.TextoDoPng, resultado.Paginas[0].Texto);
    }

    [Theory]
    [InlineData(FalhaDoOcr.Indisponivel, "não está disponível neste computador")]
    [InlineData(FalhaDoOcr.IdiomaSemPacote, "pacote de OCR do idioma es")]
    public async Task SemOcrOuSemIdiomaParaNaPrimeiraPaginaEAvisa(FalhaDoOcr falha, string aviso)
    {
        _leitor.FalhaFixa = falha;

        var resultado = await LerAsync(EscaneadoDeTeste.Criar(TextoDaPagina, TextoDaPagina, TextoDaPagina), "es");

        Assert.Equal(1, _leitor.Chamadas); // as outras falhariam igual
        Assert.Equal(0, resultado.Tentadas);
        Assert.All(resultado.Paginas, p => Assert.False(p.TemTexto));
        Assert.Contains(aviso, resultado.Aviso, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FalhaNumaPaginaNaoParaAsOutras()
    {
        var resultado = await LerAsync(EscaneadoDeTeste.Criar("FALHA:Erro", TextoDaPagina, "FALHA:ImagemInvalida"));

        Assert.Equal([false, true, false], resultado.Paginas.Select(p => p.TemTexto));
        Assert.Equal("O OCR falhou em 2 páginas.", resultado.Aviso);
    }

    [Fact]
    public async Task LivroSemPaginasSemTextoNemAbreOPdfDeNovo()
    {
        var pdf = PdfDeTeste.Criar(PdfDeTeste.TextoPadrao);
        var paginas = ExtratorDePdf.Extrair(new MemoryStream(pdf), TestContext.Current.CancellationToken);

        var resultado = await new LeituraPorOcr(_leitor).LerAsync(
            () => throw new InvalidOperationException("não deveria abrir"),
            paginas,
            "pt-BR",
            (_, _) => Task.CompletedTask,
            TestContext.Current.CancellationToken);

        Assert.Same(paginas, resultado.Paginas);
        Assert.Equal(0, _leitor.Chamadas);
    }

    [Fact]
    public void JpegDaPaginaVaiComoEstaNoPdf()
    {
        var jpeg = EscaneadoDeTeste.Jpeg(TextoDaPagina);
        var pdf = EscaneadoDeTeste.Criar(TextoDaPagina, null);

        var imagens = ExtratorDePdf.ImagensDasPaginas(new MemoryStream(pdf), [1, 2], TestContext.Current.CancellationToken).ToList();

        Assert.Equal(jpeg, imagens[0].Bytes);
        Assert.True(imagens[0].TemImagemGrande);
        Assert.Null(imagens[1].Bytes);
        Assert.False(imagens[1].TemImagemGrande); // ilustração: menos da metade da página
    }
}
