namespace AssistenteMestre.Api.Features.Mesa;

/// <summary>
/// Orçamento do contexto da IA na Mesa (decisão 8 da fatia 6). Menor que o da preparação: o
/// mestre espera com o grupo na mesa, e o que mais pesa é o plano da sessão, que entra inteiro.
/// </summary>
public sealed class MesaOpcoes
{
    public const string Secao = "Mesa";

    /// <summary>Ambientação e história troncal entram pelo fim, que costuma ser o mais recente.</summary>
    public int CaracteresDaAmbientacao { get; set; } = 600;

    public int CaracteresDaHistoriaTroncal { get; set; } = 1_000;

    /// <summary>Resumo da última sessão encerrada (decisão 9 da fatia 7), pelo fim.</summary>
    public int CaracteresDaUltimaSessao { get; set; } = 600;

    /// <summary>Soma das linhas dos elementos. Os alterados mais recentemente entram primeiro.</summary>
    public int CaracteresDosElementos { get; set; } = 1_500;

    public int CaracteresPorElemento { get; set; } = 140;

    /// <summary>Passos anteriores da própria Mesa (pedidos, opções e detalhes), dos mais novos para os mais antigos.</summary>
    public int CaracteresDoHistorico { get; set; } = 2_500;

    public int PassosDoHistorico { get; set; } = 6;

    /// <summary>Limite da resposta em JSON. Três opções curtas cabem em cerca de 250.</summary>
    public int TokensDasOpcoes { get; set; } = 400;

    /// <summary>Limite do detalhe: cerca de 150 palavras, com folga.</summary>
    public int TokensDoDetalhe { get; set; } = 450;

    /// <summary>
    /// keep_alive das chamadas da Mesa (decisão 7): o modelo fica na memória entre um pedido e
    /// outro durante o jogo. O padrão da preparação é 10 minutos.
    /// </summary>
    public string ManterCarregado { get; set; } = "2h";

    /// <summary>Teto contra uso acidental, não barreira de segurança.</summary>
    public int MensagensPorMesa { get; set; } = 300;
}
