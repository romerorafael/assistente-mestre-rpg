using AssistenteMestre.Api.Features.Campanhas;

namespace AssistenteMestre.Api.UnitTests.Campanhas;

public sealed class CampanhaTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    private static Campanha Criar(string? ambientacao = null, string? historia = null) =>
        Campanha.Criar(Guid.NewGuid(), new DadosDaCampanha { Nome = "Vale", Ambientacao = ambientacao, HistoriaTroncal = historia }, Agora);

    [Fact]
    public void AcrescentaUmParagrafoAoFim()
    {
        var campanha = Criar(ambientacao: "Começo.", historia: "Parte um.");

        Assert.True(campanha.Acrescentar(naHistoriaTroncal: true, "  Parte dois.  ", Agora.AddHours(1)));
        Assert.True(campanha.Acrescentar(naHistoriaTroncal: false, "Mais.", Agora.AddHours(1)));

        Assert.Equal("Parte um.\n\nParte dois.", campanha.HistoriaTroncal);
        Assert.Equal("Começo.\n\nMais.", campanha.Ambientacao);
        Assert.Equal(Agora.AddHours(1), campanha.AtualizadaEm);
    }

    [Fact]
    public void CampoVazioRecebeSoOTexto()
    {
        var campanha = Criar();

        Assert.True(campanha.Acrescentar(naHistoriaTroncal: false, "Primeiro.", Agora));

        Assert.Equal("Primeiro.", campanha.Ambientacao);
    }

    [Fact]
    public void RecusaSemMudarQuandoPassaDoLimite()
    {
        var atual = new string('a', Campanha.TamanhoMaximoAmbientacao - 5);
        var campanha = Criar(ambientacao: atual);

        Assert.False(campanha.Acrescentar(naHistoriaTroncal: false, "longo demais", Agora.AddHours(1)));

        Assert.Equal(atual, campanha.Ambientacao);
        Assert.Equal(Agora, campanha.AtualizadaEm);
    }
}
