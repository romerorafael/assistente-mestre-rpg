using System.Globalization;
using System.Text.RegularExpressions;

namespace AssistenteMestre.Api.Features.Consulta;

/// <summary>
/// Acha os números de trecho citados pela IA, como [2], [1, 3] ou [1][4]. Só os números
/// valem: livro e página vêm do banco (ADR 0013). Um número que não corresponde a nenhum
/// trecho enviado é descartado.
/// </summary>
public static partial class LeitorDeCitacoes
{
    public static int[] Ler(string resposta, int quantidadeDeTrechos)
    {
        var citados = new List<int>();
        foreach (Match marca in Marcas().Matches(resposta))
        {
            foreach (Match numero in Numeros().Matches(marca.Value))
            {
                if (int.TryParse(numero.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
                    && n >= 1 && n <= quantidadeDeTrechos && !citados.Contains(n))
                {
                    citados.Add(n);
                }
            }
        }

        return [.. citados];
    }

    [GeneratedRegex(@"\[\s*\d{1,3}(?:\s*(?:,|;|e)\s*\d{1,3})*\s*\]")]
    private static partial Regex Marcas();

    [GeneratedRegex(@"\d{1,3}")]
    private static partial Regex Numeros();
}
