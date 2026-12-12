namespace AssistenteMestre.Api.Infraestrutura.Ia;

/// <summary>
/// IA local (ADR 0006). Os valores padrão vêm da fatia 0; tudo pode ser trocado no
/// appsettings sem mudar código.
/// </summary>
public sealed class IaOpcoes
{
    public const string Secao = "Ia";

    /// <summary>Endereço do Ollama, que roda no próprio notebook (ADR 0011).</summary>
    public Uri Endereco { get; set; } = new("http://localhost:11434");

    /// <summary>Modelo de vetores. Trocar o modelo faz os livros serem indexados de novo.</summary>
    public string ModeloDeVetores { get; set; } = "bge-m3";

    /// <summary>
    /// Camadas do modelo de vetores na placa de vídeo (num_gpu). 99 = todas, 0 = só no
    /// processador, vazio = o Ollama decide. Na fatia 0, a placa foi a opção mais segura
    /// em memória e o processador, a mais rápida.
    /// </summary>
    public int? CamadasNaPlacaVetores { get; set; } = 99;

    /// <summary>Modelo que escreve as respostas. Na fatia 0, o 4B foi o padrão; o 8B só com programas fechados.</summary>
    public string ModeloDeResposta { get; set; } = "qwen3.5:4b";

    /// <summary>Camadas do modelo de resposta na placa. Com todas (99), a fatia 0 mediu 2,5 vezes mais velocidade.</summary>
    public int? CamadasNaPlacaResposta { get; set; } = 99;

    /// <summary>
    /// Tokens de contexto (num_ctx). Seis trechos ocuparam até cerca de 2.450 na fatia 0; as regras
    /// da casa no limite somam 843 (fatia 4) e a resposta reserva 700. Com 4.096, o pior caso não
    /// cabia; 6.144 ficou 100% na placa (3,2 GB em vez de 3,1 GB), sem perder velocidade.
    /// </summary>
    public int TamanhoDoContexto { get; set; } = 6144;

    /// <summary>Limite da resposta (num_predict), para caber no tempo e não copiar os trechos inteiros.</summary>
    public int MaximoDeTokens { get; set; } = 700;

    /// <summary>Quanto tempo o Ollama mantém o modelo carregado depois do uso.</summary>
    public string ManterCarregado { get; set; } = "10m";

    /// <summary>Trechos enviados por chamada ao gerar vetores.</summary>
    public int TrechosPorLote { get; set; } = 16;

    public int SegundosDeEspera { get; set; } = 120;
}
