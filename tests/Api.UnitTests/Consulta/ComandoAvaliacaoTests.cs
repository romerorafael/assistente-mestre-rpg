using AssistenteMestre.Api.Features.Consulta;

namespace AssistenteMestre.Api.UnitTests.Consulta;

public sealed class ComandoAvaliacaoTests
{
    private static readonly Guid Livro = Guid.NewGuid();
    private static readonly Guid Outro = Guid.NewGuid();

    private static TrechoEncontrado T(Guid livro, int pagina) => new(livro, "Livro", pagina, null, 1, "texto", false);

    [Fact]
    public void PosicaoDoPrimeiroTrechoDoLivroNumaDasPaginas() =>
        Assert.Equal(3, ComandoAvaliacao.Posicao([T(Livro, 9), T(Outro, 172), T(Livro, 173), T(Livro, 172)], Livro, [172, 173]));

    [Fact]
    public void MesmaPaginaEmOutroLivroNaoConta() =>
        Assert.Null(ComandoAvaliacao.Posicao([T(Outro, 172)], Livro, [172]));
}
