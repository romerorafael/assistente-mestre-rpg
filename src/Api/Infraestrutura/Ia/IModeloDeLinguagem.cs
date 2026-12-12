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
public interface IModeloDeLinguagem
{
    IAsyncEnumerable<string> ResponderAsync(IReadOnlyList<MensagemDoChat> mensagens, CancellationToken cancelamento);

    /// <summary>
    /// Resposta inteira, sem fluxo, num JSON que segue o esquema (ADR 0015). O esquema garante o
    /// formato, não o conteúdo: quem chama confere cada campo.
    /// </summary>
    Task<string> GerarJsonAsync(
        IReadOnlyList<MensagemDoChat> mensagens, JsonElement esquema, int maximoDeTokens, CancellationToken cancelamento);
}
