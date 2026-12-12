namespace AssistenteMestre.Api.Features.RegrasDaCasa;

/// <summary>
/// Regra ou interpretação do mestre (glossário). Sem campanha, vale para toda a biblioteca;
/// com campanha, só para ela. Na consulta, prevalece sobre o livro, e a divergência é
/// mostrada (regra 7 do domínio).
/// </summary>
public sealed class RegraDaCasa
{
    public const int TamanhoMaximoTexto = 500;

    /// <summary>
    /// Caracteres somados por escopo (biblioteca, ou cada campanha). As regras vão inteiras para
    /// a IA: os dois escopos no limite, com as marcas e a instrução 9, mediram 843 tokens no modelo
    /// de resposta (fatia 4). Junto dos seis trechos, de uma pergunta longa e da resposta, isso
    /// pede o contexto de 6.144 tokens (IaOpcoes.TamanhoDoContexto).
    /// </summary>
    public const int CaracteresPorEscopo = 1_000;

    public Guid Id { get; private set; }
    public Guid MestreId { get; private set; }
    public Guid? CampanhaId { get; private set; }
    public string Texto { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }

    private RegraDaCasa()
    {
        Texto = string.Empty;
    }

    /// <param name="campanhaId">Já conferida como do mestre; vazio para a biblioteca.</param>
    public static RegraDaCasa Criar(Guid mestreId, Guid? campanhaId, string texto, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(agora),
        MestreId = mestreId,
        CampanhaId = campanhaId,
        Texto = texto.Trim(),
        CriadaEm = agora,
    };

    public void Alterar(string texto) => Texto = texto.Trim();
}
