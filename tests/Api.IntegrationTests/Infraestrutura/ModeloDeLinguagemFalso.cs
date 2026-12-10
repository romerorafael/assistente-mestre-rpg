using System.Runtime.CompilerServices;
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

    public IReadOnlyList<MensagemDoChat>? UltimasMensagens { get; private set; }

    public int Chamadas { get; private set; }

    public void Restaurar()
    {
        Roteiro = RoteiroPadrao;
        FalharDepoisDe = null;
    }

    public async IAsyncEnumerable<string> ResponderAsync(
        IReadOnlyList<MensagemDoChat> mensagens, [EnumeratorCancellation] CancellationToken cancelamento)
    {
        Chamadas++;
        UltimasMensagens = mensagens;
        for (var i = 0; i < Roteiro.Length; i++)
        {
            if (i == FalharDepoisDe)
            {
                throw new IaIndisponivelException("A IA local não respondeu. Confira se o Ollama está aberto.");
            }

            await Task.Yield();
            yield return Roteiro[i];
        }
    }
}
