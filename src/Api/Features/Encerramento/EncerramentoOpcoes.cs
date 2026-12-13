namespace AssistenteMestre.Api.Features.Encerramento;

/// <summary>
/// Orçamento da chamada de propostas do encerramento (ADR 0017). O resumo entra inteiro (até
/// 4.000 caracteres): é o único fato. A lista de elementos tem teto, e os citados no resumo
/// entram primeiro.
/// </summary>
public sealed class EncerramentoOpcoes
{
    public const string Secao = "Encerramento";

    /// <summary>Fim da história troncal, para a IA não propor o que já está lá.</summary>
    public int CaracteresDaHistoriaTroncal { get; set; } = 800;

    /// <summary>Soma das linhas dos elementos numerados.</summary>
    public int CaracteresDosElementos { get; set; } = 2_500;

    public int CaracteresPorElemento { get; set; } = 160;

    /// <summary>Mais que as 5 da preparação: uma sessão costuma mexer em mais coisas (decisão 6 da fatia 7).</summary>
    public int PropostasPorPedido { get; set; } = 8;

    /// <summary>Limite da resposta em JSON. Oito propostas curtas cabem em cerca de 1.000.</summary>
    public int TokensDasPropostas { get; set; } = 1_500;
}
