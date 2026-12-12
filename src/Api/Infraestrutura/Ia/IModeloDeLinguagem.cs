using System.Text.Json;

namespace AssistenteMestre.Api.Infraestrutura.Ia;

public enum PapelNoChat
{
    Sistema,
    Usuario,

    /// <summary>Resposta anterior da IA, no histórico de uma conversa (fatia 5).</summary>
    Assistente,
}

public sealed record MensagemDoChat(PapelNoChat Papel, string Conteudo);

/// <summary>
/// Escreve a resposta a partir das mensagens, aos pedaços, para que a tela mostre o texto
/// enquanto ele é gerado (ADR 0008). Atrás de uma interface pelos mesmos motivos do
/// <see cref="IGeradorDeVetores"/> (ADR 0006).
/// </summary>
/// <summary>
/// Ajustes de uma chamada. Sem eles, valem os do appsettings (seção Ia).
/// </summary>
/// <param name="MaximoDeTokens">Limite da resposta (num_predict).</param>
/// <param name="ManterCarregado">Quanto tempo o Ollama mantém o modelo na memória depois (keep_alive).</param>
public sealed record AjustesDaChamada(int? MaximoDeTokens = null, string? ManterCarregado = null);

public interface IModeloDeLinguagem
{
    IAsyncEnumerable<string> ResponderAsync(
        IReadOnlyList<MensagemDoChat> mensagens, CancellationToken cancelamento, AjustesDaChamada? ajustes = null);

    /// <summary>
    /// Resposta inteira, sem fluxo, num JSON que segue o esquema (ADR 0015). O esquema garante o
    /// formato, não o conteúdo: quem chama confere cada campo.
    /// </summary>
    Task<string> GerarJsonAsync(
        IReadOnlyList<MensagemDoChat> mensagens,
        JsonElement esquema,
        int maximoDeTokens,
        CancellationToken cancelamento,
        string? manterCarregado = null);

    /// <summary>
    /// Carrega o modelo na memória sem gerar nada, para o primeiro pedido não esperar o
    /// carregamento (ADR 0016), e o mantém lá pelo tempo pedido.
    /// </summary>
    Task AquecerAsync(string manterCarregado, CancellationToken cancelamento);
}
