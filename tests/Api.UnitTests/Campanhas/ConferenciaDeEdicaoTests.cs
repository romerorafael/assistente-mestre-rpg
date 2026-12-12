using AssistenteMestre.Api.Features.Campanhas;

namespace AssistenteMestre.Api.UnitTests.Campanhas;

public sealed class ConferenciaDeEdicaoTests
{
    private static EdicaoDoLivro Livro(string? sistema, string? edicao) => new(sistema, edicao);

    [Fact]
    public void LivrosIguaisNaoGeramAlerta() =>
        Assert.Empty(ConferenciaDeEdicao.Conferir(
            "Sistema A", "2ª edição", [Livro("Sistema A", "2ª edição"), Livro("Sistema A", "2ª edição")]));

    [Fact]
    public void IgnoraMaiusculasAcentosEspacosEOrdinal() =>
        Assert.Empty(ConferenciaDeEdicao.Conferir(
            "sistema a", "2a  Edicao", [Livro("Sistema  A", "2ª Edição"), Livro(" SISTEMA A ", "2A EDIÇÃO")]));

    [Fact]
    public void EdicoesDiferentesGeramAlertaComAsGrafiasOriginais()
    {
        var alertas = ConferenciaDeEdicao.Conferir(
            null, null, [Livro("Sistema A", "2ª edição"), Livro("Sistema A", "3ª edição"), Livro("sistema a", "2a edicao")]);

        var alerta = Assert.Single(alertas);
        Assert.Equal(CampoDaEdicao.Edicao, alerta.Campo);
        Assert.Equal(["2ª edição", "3ª edição"], alerta.Valores);
    }

    [Fact]
    public void ValorDaCampanhaVemPrimeiroEContaNaComparacao()
    {
        var alertas = ConferenciaDeEdicao.Conferir("Sistema B", null, [Livro("Sistema A", null)]);

        var alerta = Assert.Single(alertas);
        Assert.Equal(CampoDaEdicao.Sistema, alerta.Campo);
        Assert.Equal(["Sistema B", "Sistema A"], alerta.Valores);
    }

    [Fact]
    public void ValorVazioNaoContradizNada() =>
        Assert.Empty(ConferenciaDeEdicao.Conferir(
            "Sistema A", "  ", [Livro(null, "2ª edição"), Livro("Sistema A", null), Livro("", "")]));

    [Fact]
    public void SistemaEEdicaoDiferentesGeramDoisAlertas()
    {
        var alertas = ConferenciaDeEdicao.Conferir(null, null, [Livro("A", "1"), Livro("B", "2")]);

        Assert.Equal([CampoDaEdicao.Sistema, CampoDaEdicao.Edicao], alertas.Select(a => a.Campo));
    }

    [Fact]
    public void SemLivrosNaoHaAlerta() =>
        Assert.Empty(ConferenciaDeEdicao.Conferir("Sistema A", "1", []));
}
