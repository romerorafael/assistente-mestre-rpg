namespace AssistenteMestre.Api.Infraestrutura.Ia;

public enum PapelNoChat
{
    Sistema,
    Usuario,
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
}
