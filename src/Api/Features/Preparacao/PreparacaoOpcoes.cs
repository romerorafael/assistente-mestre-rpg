namespace AssistenteMestre.Api.Features.Preparacao;

/// <summary>
/// Orçamento do contexto da IA na preparação (decisões 3 e 4 da fatia 5). A campanha aceita
/// dezenas de milhares de caracteres e a conversa cresce, mas o modelo lê poucos milhares de
/// tokens: cada parte tem um teto em caracteres, medido no modelo (docs/fatia-5.md).
/// </summary>
public sealed class PreparacaoOpcoes
{
    public const string Secao = "Preparacao";

    /// <summary>Menos que os 6 da consulta: a campanha e o histórico também ocupam o contexto.</summary>
    public int TrechosPorMensagem { get; set; } = 4;

    /// <summary>Ambientação e história troncal mais longas são cortadas pelo começo: o fim costuma ser o mais recente.</summary>
    public int CaracteresDaAmbientacao { get; set; } = 1_200;

    public int CaracteresDaHistoriaTroncal { get; set; } = 2_000;

    /// <summary>Soma das linhas dos elementos. Os alterados mais recentemente entram primeiro.</summary>
    /// <summary>Resumo da última sessão encerrada (decisão 9 da fatia 7), pelo fim.</summary>
    public int CaracteresDaUltimaSessao { get; set; } = 1_200;

    public int CaracteresDosElementos { get; set; } = 1_500;

    /// <summary>Descrição de cada elemento na linha dele.</summary>
    public int CaracteresPorElemento { get; set; } = 160;

    public int CaracteresDosPersonagens { get; set; } = 400;

    /// <summary>Mensagens anteriores da conversa, das mais novas para as mais antigas.</summary>
    public int CaracteresDoHistorico { get; set; } = 3_000;

    public int MensagensDoHistorico { get; set; } = 6;

    /// <summary>Tetos contra uso acidental, não barreiras de segurança.</summary>
    public int ConversasPorCampanha { get; set; } = 100;

    public int MensagensPorConversa { get; set; } = 200;

    /// <summary>Propostas por pedido (ADR 0015): poucas, para o mestre conseguir decidir uma a uma.</summary>
    public int PropostasPorPedido { get; set; } = 5;

    public int PropostasPendentes { get; set; } = 50;

    /// <summary>Limite da resposta em JSON (num_predict). Cinco propostas curtas cabem em cerca de 800.</summary>
    public int TokensDasPropostas { get; set; } = 1_200;

    /// <summary>Parte da conversa lida para gerar propostas, das mensagens mais novas para as mais antigas.</summary>
    public int CaracteresDaConversaNasPropostas { get; set; } = 4_000;

    public int MensagensNasPropostas { get; set; } = 4;

    /// <summary>Fim da ambientação e da história troncal, para a IA não propor o que já está lá.</summary>
    public int CaracteresDoFimDaCampanhaNasPropostas { get; set; } = 600;
}
