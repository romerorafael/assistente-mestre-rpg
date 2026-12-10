using AssistenteMestre.Api.Features.Biblioteca;

namespace AssistenteMestre.Api.UnitTests.Biblioteca;

public sealed class DivisorDeTrechosTests
{
    /// <summary>Texto com palavras numeradas: "p1 p2 p3 ...", para conferir cortes e sobreposições.</summary>
    private static string Palavras(int quantidade) =>
        string.Join(' ', Enumerable.Range(1, quantidade).Select(i => $"p{i}"));

    private static string[] PalavrasDe(TrechoDividido trecho) => trecho.Texto.Split(' ');

    [Fact]
    public void PaginaCurtaViraUmTrechoSo()
    {
        var trechos = DivisorDeTrechos.Dividir(7, Palavras(50)).ToList();

        var trecho = Assert.Single(trechos);
        Assert.Equal(7, trecho.Pagina);
        Assert.Equal(1, trecho.Ordem);
        Assert.Equal(50, PalavrasDe(trecho).Length);
    }

    [Fact]
    public void PaginaLongaViraTrechosComSobreposicao()
    {
        var trechos = DivisorDeTrechos.Dividir(1, Palavras(600)).ToList();

        Assert.Equal([1, 2, 3], trechos.Select(t => t.Ordem));
        Assert.Equal(DivisorDeTrechos.PalavrasPorTrecho, PalavrasDe(trechos[0]).Length);
        // O segundo trecho começa repetindo as últimas palavras do primeiro.
        Assert.Equal(PalavrasDe(trechos[0])[^DivisorDeTrechos.PalavrasSobrepostas..], PalavrasDe(trechos[1])[..DivisorDeTrechos.PalavrasSobrepostas]);
        Assert.Equal("p600", PalavrasDe(trechos[^1])[^1]);
    }

    [Fact]
    public void SobraPequenaEntraNoTrechoAnterior()
    {
        // 220 + 59 palavras: menos que a sobra mínima depois do primeiro corte.
        var trechos = DivisorDeTrechos.Dividir(1, Palavras(DivisorDeTrechos.PalavrasPorTrecho + DivisorDeTrechos.SobraMinima - 1)).ToList();

        var trecho = Assert.Single(trechos);
        Assert.Equal(DivisorDeTrechos.PalavrasPorTrecho + DivisorDeTrechos.SobraMinima - 1, PalavrasDe(trecho).Length);
    }

    [Fact]
    public void NenhumaPalavraSePerde()
    {
        var trechos = DivisorDeTrechos.Dividir(1, Palavras(1000)).ToList();

        var todas = trechos.SelectMany(PalavrasDe).Distinct().Count();
        Assert.Equal(1000, todas);
    }

    [Fact]
    public void QuebrasDeLinhaEEspacosRepetidosViramUmEspaco()
    {
        var trecho = Assert.Single(DivisorDeTrechos.Dividir(1, "Regra  da\ncasa\t\tvale"));

        Assert.Equal("Regra da casa vale", trecho.Texto);
    }

    [Fact]
    public void PaginaVaziaNaoGeraTrecho() =>
        Assert.Empty(DivisorDeTrechos.Dividir(1, "  \n "));
}
