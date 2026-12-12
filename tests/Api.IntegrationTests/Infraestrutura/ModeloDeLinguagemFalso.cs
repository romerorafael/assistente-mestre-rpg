using System.Runtime.CompilerServices;
using System.Text.Json;
using AssistenteMestre.Api.Infraestrutura.Ia;

namespace AssistenteMestre.Api.IntegrationTests.Infraestrutura;

/// <summary>Substitui o modelo de resposta: devolve um roteiro fixo, aos pedaços.</summary>
public sealed class ModeloDeLinguagemFalso : IModeloDeLinguagem
{
    public static readonly string[] RoteiroPadrao = ["Fato do livro [1].", " Conclusao: veja [1] e [9]."];

    /// <summary>Pedaços da próxima resposta.</summary>
    public string[] Roteiro { get; set; } = RoteiroPadrao;

    /// <summary>Se preenchido, a IA "cai" depois de enviar este número de pedaços.</summary>
    public int? FalharDepoisDe { get; set; }

    /// <summary>Se preenchido, a IA para de mandar pedaços depois deste número, até o pedido ser cancelado.</summary>
    public int? TravarDepoisDe { get; set; }

    public IReadOnlyList<MensagemDoChat>? UltimasMensagens { get; private set; }

    /// <summary>JSON devolvido pela próxima geração de propostas.</summary>
    public string Json { get; set; } = JsonPadrao;

    public const string JsonPadrao = """{"propostas":[]}""";

    /// <summary>Se verdadeiro, a geração em JSON falha como se o Ollama estivesse fechado.</summary>
    public bool FalharNoJson { get; set; }

    public JsonElement? UltimoEsquema { get; private set; }

    public int Chamadas { get; private set; }

    public int Aquecimentos { get; private set; }

    /// <summary>keep_alive pedido na última chamada; nulo quando vale o padrão.</summary>
    public string? UltimoManterCarregado { get; private set; }

    public void Restaurar()
    {
        Roteiro = RoteiroPadrao;
        FalharDepoisDe = null;
        TravarDepoisDe = null;
        Json = JsonPadrao;
        FalharNoJson = false;
    }

    public Task<string> GerarJsonAsync(
        IReadOnlyList<MensagemDoChat> mensagens,
        JsonElement esquema,
        int maximoDeTokens,
        CancellationToken cancelamento,
        string? manterCarregado = null)
    {
        Chamadas++;
        UltimasMensagens = mensagens;
        UltimoEsquema = esquema;
        UltimoManterCarregado = manterCarregado;
        return FalharNoJson
            ? throw new IaIndisponivelException("A IA local não respondeu. Confira se o Ollama está aberto.")
            : Task.FromResult(Json);
    }

    public Task AquecerAsync(string manterCarregado, CancellationToken cancelamento)
    {
        Aquecimentos++;
        UltimoManterCarregado = manterCarregado;
        return FalharNoJson
            ? throw new IaIndisponivelException("A IA local não respondeu. Confira se o Ollama está aberto.")
            : Task.CompletedTask;
    }

    public async IAsyncEnumerable<string> ResponderAsync(
        IReadOnlyList<MensagemDoChat> mensagens,
        [EnumeratorCancellation] CancellationToken cancelamento,
        AjustesDaChamada? ajustes = null)
    {
        Chamadas++;
        UltimasMensagens = mensagens;
        UltimoManterCarregado = ajustes?.ManterCarregado;
        for (var i = 0; i < Roteiro.Length; i++)
        {
            if (i == FalharDepoisDe)
            {
                throw new IaIndisponivelException("A IA local não respondeu. Confira se o Ollama está aberto.");
            }

            if (i == TravarDepoisDe)
            {
                await Task.Delay(Timeout.Infinite, cancelamento);
            }

            await Task.Yield();
            yield return Roteiro[i];
        }
    }
}
