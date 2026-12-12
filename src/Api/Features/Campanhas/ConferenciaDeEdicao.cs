using System.Globalization;
using System.Text;

namespace AssistenteMestre.Api.Features.Campanhas;

public enum CampoDaEdicao
{
    Sistema,
    Edicao,
}

/// <summary>Valores diferentes de sistema ou de edição entre a campanha e os livros dela.</summary>
public sealed record AlertaDeEdicao(CampoDaEdicao Campo, string[] Valores);

/// <summary>Sistema e edição de um livro escolhido para a campanha.</summary>
public sealed record EdicaoDoLivro(string? Sistema, string? Edicao);

/// <summary>
/// Regra 3 do domínio: misturar edições gera alerta, sem bloquear. Sistema e edição são
/// texto livre, então a comparação ignora maiúsculas, acentos e espaços ("20ª Edição" e
/// "20a edicao" são iguais). Grafias diferentes da mesma edição ("20ª ed.") ainda geram
/// alerta: é só um aviso, e o mestre decide se ignora.
/// </summary>
public static class ConferenciaDeEdicao
{
    public static AlertaDeEdicao[] Conferir(string? sistema, string? edicao, IEnumerable<EdicaoDoLivro> livros)
    {
        var lista = livros.ToList();
        return new[]
            {
                Alerta(CampoDaEdicao.Sistema, sistema, lista.Select(l => l.Sistema)),
                Alerta(CampoDaEdicao.Edicao, edicao, lista.Select(l => l.Edicao)),
            }
            .OfType<AlertaDeEdicao>()
            .ToArray();
    }

    private static AlertaDeEdicao? Alerta(CampoDaEdicao campo, string? daCampanha, IEnumerable<string?> dosLivros)
    {
        // A campanha vem primeiro: a primeira grafia de cada valor é a exibida. Vazio não conta,
        // porque um livro sem edição informada não contradiz nada.
        var distintos = new[] { daCampanha }
            .Concat(dosLivros)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!.Trim())
            .DistinctBy(Normalizar, StringComparer.Ordinal)
            .ToArray();
        return distintos.Length > 1 ? new AlertaDeEdicao(campo, distintos) : null;
    }

    /// <summary>
    /// Sem acentos, minúsculas e sem espaços. A decomposição de compatibilidade (NFKD)
    /// também transforma "ª" em "a".
    /// </summary>
    internal static string Normalizar(string texto)
    {
        var decomposto = texto.Normalize(NormalizationForm.FormKD);
        var resultado = new StringBuilder(decomposto.Length);
        foreach (var caractere in decomposto)
        {
            if (char.IsWhiteSpace(caractere)
                || CharUnicodeInfo.GetUnicodeCategory(caractere) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            resultado.Append(char.ToLowerInvariant(caractere));
        }

        return resultado.ToString();
    }
}
