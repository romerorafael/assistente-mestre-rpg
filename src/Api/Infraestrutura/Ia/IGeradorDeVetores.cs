namespace AssistenteMestre.Api.Infraestrutura.Ia;

/// <summary>
/// Transforma textos em vetores para a busca por significado (ADR 0005). Fica atrás de
/// uma interface para que trocar de provedor afete só a implementação (ADR 0006) e para
/// que os testes usem uma versão determinística, sem o Ollama.
/// </summary>
public interface IGeradorDeVetores
{
    /// <summary>Nome do modelo; vetores de modelos diferentes não podem ser comparados.</summary>
    string Modelo { get; }

    /// <summary>Um vetor por texto, na mesma ordem.</summary>
    Task<IReadOnlyList<float[]>> GerarAsync(IReadOnlyList<string> textos, CancellationToken cancelamento);
}

/// <summary>
/// A IA local não está acessível (desligada, carregando ou sem resposta). É passageiro:
/// quem chamou tenta de novo mais tarde.
/// </summary>
public sealed class IaIndisponivelException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);
