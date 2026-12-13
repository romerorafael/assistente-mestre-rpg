using AssistenteMestre.Api.Features.Biblioteca;

namespace AssistenteMestre.Api.UnitTests.Biblioteca;

public sealed class LivroTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private static Livro NovoLivro(string nomeArquivo = "livro.pdf") =>
        Livro.Criar(Guid.NewGuid(), "  Título  ", " ", null, "pt-BR", nomeArquivo, 10, Agora);

    [Fact]
    public void ComecaPendenteComCamposAparados()
    {
        var livro = NovoLivro();

        Assert.Equal(SituacaoLivro.Pendente, livro.Situacao);
        Assert.Equal("Título", livro.Titulo);
        Assert.Null(livro.Sistema);
        Assert.Equal(Agora, livro.EnviadoEm);
    }

    [Theory]
    [InlineData(@"C:\pasta\Meu livro.pdf", "Meu livro.pdf")]
    [InlineData("../../etc/livro.pdf", "livro.pdf")]
    [InlineData("   ", "livro.pdf")]
    public void NomeDoArquivoPerdeAPasta(string enviado, string esperado) =>
        Assert.Equal(esperado, NovoLivro(enviado).NomeArquivo);

    [Fact]
    public void ChaveDoArquivoUsaSoGuids()
    {
        var livro = NovoLivro("../nome perigoso.pdf");

        Assert.Equal($"{livro.MestreId:N}/{livro.Id:N}.pdf", livro.ChaveDoArquivo);
    }

    [Theory]
    [InlineData(10, 4, false)]
    [InlineData(10, 5, true)]
    [InlineData(10, 10, true)]
    public void PareceEscaneadoComMetadeOuMaisDasPaginasSemTexto(int total, int semTexto, bool esperado)
    {
        var livro = NovoLivro();

        livro.Concluir(total, semTexto, Agora);

        Assert.Equal(esperado, livro.PareceEscaneado);
    }

    [Fact]
    public void FalharGuardaOErroLimitado()
    {
        var livro = NovoLivro();

        livro.Falhar(new string('x', 600), Agora);

        Assert.Equal(SituacaoLivro.Falhou, livro.Situacao);
        Assert.Equal(Livro.TamanhoMaximoErro, livro.Erro!.Length);
    }

    [Fact]
    public void LerDeNovoPorOcrSoComLivroConcluidoComPaginasSemTexto()
    {
        var semPaginasSemTexto = NovoLivro();
        semPaginasSemTexto.Concluir(10, 0, Agora);
        var comPaginasSemTexto = NovoLivro();
        comPaginasSemTexto.Concluir(10, 3, 3, 0, "aviso", Agora);

        Assert.False(NovoLivro().PodeLerPorOcr); // ainda pendente
        Assert.False(semPaginasSemTexto.PodeLerPorOcr);
        Assert.Throws<InvalidOperationException>(semPaginasSemTexto.LerDeNovoPorOcr);

        comPaginasSemTexto.LerDeNovoPorOcr();

        Assert.Equal(SituacaoLivro.Pendente, comPaginasSemTexto.Situacao);
        Assert.Equal(0, comPaginasSemTexto.Tentativas);
        Assert.Null(comPaginasSemTexto.PaginasParaOcr);
        Assert.Null(comPaginasSemTexto.AvisoDoOcr);
        Assert.False(comPaginasSemTexto.PodeLerPorOcr);
    }

    [Fact]
    public void ConcluirGuardaOResultadoDoOcrComOAvisoLimitado()
    {
        var livro = NovoLivro();

        livro.Concluir(10, 1, 4, 3, new string('a', 600), Agora);

        Assert.Equal((4, 3), (livro.PaginasParaOcr, livro.PaginasLidasPorOcr));
        Assert.Equal(Livro.TamanhoMaximoErro, livro.AvisoDoOcr!.Length);
    }
}
