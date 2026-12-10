using System.Globalization;
using System.Text;
using AssistenteMestre.Api.Infraestrutura.Ia;

namespace AssistenteMestre.Api.IntegrationTests.Infraestrutura;

/// <summary>
/// Substitui o Ollama nos testes (o CI não tem IA). Cada palavra soma 1 numa posição
/// do vetor escolhida por um hash fixo: textos com palavras em comum ficam próximos,
/// e o resultado é sempre o mesmo para o mesmo texto.
/// </summary>
public sealed class GeradorDeVetoresFalso : IGeradorDeVetores
{
    public const int Dimensoes = 256;

    /// <summary>Falso simula a IA desligada.</summary>
    public bool Disponivel { get; set; } = true;

    /// <summary>Falha só quando algum texto contém esta marca: segura um livro na indexação sem afetar a busca.</summary>
    public string? MarcaQueFalha { get; set; }

    public string Modelo { get; set; } = "falso-1";

    public int Chamadas { get; private set; }

    public Task<IReadOnlyList<float[]>> GerarAsync(IReadOnlyList<string> textos, CancellationToken cancelamento)
    {
        Chamadas++;
        if (!Disponivel || (MarcaQueFalha is { } marca && textos.Any(t => t.Contains(marca, StringComparison.Ordinal))))
        {
            throw new IaIndisponivelException("IA desligada no teste.");
        }

        return Task.FromResult<IReadOnlyList<float[]>>(textos.Select(Vetor).ToList());
    }

    public static float[] Vetor(string texto)
    {
        var vetor = new float[Dimensoes];
        foreach (var palavra in Palavras(texto))
        {
            vetor[PosicaoFixa(palavra)] += 1;
        }

        var norma = MathF.Sqrt(vetor.Sum(v => v * v));
        if (norma == 0)
        {
            vetor[0] = 1; // o pgvector não calcula a distância de cosseno de um vetor zero
            return vetor;
        }

        return vetor.Select(v => v / norma).ToArray();
    }

    private static IEnumerable<string> Palavras(string texto) =>
        texto.ToLower(CultureInfo.InvariantCulture)
            .Split([' ', '\n', '\t', '.', ',', ':', ';', '?', '!'], StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p.Length > 2);

    /// <summary>FNV-1a: o string.GetHashCode muda a cada execução e quebraria o determinismo.</summary>
    private static int PosicaoFixa(string palavra)
    {
        var hash = 2166136261u;
        foreach (var b in Encoding.UTF8.GetBytes(palavra))
        {
            hash = (hash ^ b) * 16777619u;
        }

        return (int)(hash % Dimensoes);
    }
}
