namespace AssistenteMestre.Api.Features.Biblioteca;

public sealed record TrechoDividido(int Pagina, int Ordem, string Texto);

/// <summary>
/// Divide o texto de cada página em trechos de tamanho parecido, com uma pequena
/// sobreposição para que uma regra cortada ao meio apareça inteira em algum trecho.
/// Os valores vêm da fatia 0 (trechos de até 220 palavras).
/// </summary>
public static class DivisorDeTrechos
{
    public const int PalavrasPorTrecho = 220;
    public const int PalavrasSobrepostas = 30;

    /// <summary>
    /// Se depois de um trecho sobrarem menos palavras novas que isto, elas entram no
    /// trecho atual: um trecho final quase todo repetido só atrapalharia a busca.
    /// </summary>
    public const int SobraMinima = 60;

    private static readonly char[] Espacos = [' ', '\n', '\t'];

    public static IEnumerable<TrechoDividido> Dividir(int pagina, string texto)
    {
        var palavras = texto.Split(Espacos, StringSplitOptions.RemoveEmptyEntries);
        var inicio = 0;
        var ordem = 1;
        while (inicio < palavras.Length)
        {
            var fim = Math.Min(inicio + PalavrasPorTrecho, palavras.Length);
            if (palavras.Length - fim < SobraMinima)
            {
                fim = palavras.Length;
            }

            yield return new TrechoDividido(pagina, ordem++, string.Join(' ', palavras[inicio..fim]));
            if (fim == palavras.Length)
            {
                yield break;
            }

            inicio = fim - PalavrasSobrepostas;
        }
    }
}
