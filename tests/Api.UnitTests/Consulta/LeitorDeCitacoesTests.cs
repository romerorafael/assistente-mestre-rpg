using AssistenteMestre.Api.Features.Consulta;

namespace AssistenteMestre.Api.UnitTests.Consulta;

public sealed class LeitorDeCitacoesTests
{
    [Theory]
    [InlineData("O ritual dura uma noite [2].", new[] { 2 })]
    [InlineData("Fatos [1, 3] e mais [1].", new[] { 1, 3 })]
    [InlineData("Junto [4][2]", new[] { 4, 2 })]
    [InlineData("Lista [1; 2] ou [3 e 5]", new[] { 1, 2, 3, 5 })]
    [InlineData("Sem citação nenhuma.", new int[0])]
    public void AchaOsNumerosNaOrdemEmQueAparecem(string resposta, int[] esperado) =>
        Assert.Equal(esperado, LeitorDeCitacoes.Ler(resposta, quantidadeDeTrechos: 6));

    [Fact]
    public void DescartaNumeroSemTrechoCorrespondente() =>
        Assert.Equal([2], LeitorDeCitacoes.Ler("Inventado [0], fora [7], certo [2], enorme [999].", quantidadeDeTrechos: 6));

    [Fact]
    public void IgnoraColchetesQueNaoSaoCitacao() =>
        Assert.Empty(LeitorDeCitacoes.Ler("Teste [dificuldade 6] e [a].", quantidadeDeTrechos: 6));
}
