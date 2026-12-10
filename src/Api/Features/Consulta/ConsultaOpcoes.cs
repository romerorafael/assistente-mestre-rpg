namespace AssistenteMestre.Api.Features.Consulta;

public sealed class ConsultaOpcoes
{
    public const string Secao = "Consulta";

    /// <summary>Trechos enviados à IA por pergunta. Na fatia 0, 6 melhorou sem deixar mais lento.</summary>
    public int TrechosPorPergunta { get; set; } = 6;

    /// <summary>Quantos trechos de cada lista (significado e palavras) entram na fusão.</summary>
    public int CandidatosPorLista { get; set; } = 40;
}
