namespace AssistenteMestre.Api.Features.Biblioteca;

/// <summary>
/// Escolhe a configuração de texto do PostgreSQL pelo idioma do livro. Com ela, a busca
/// por palavras acha "rituais" ao procurar "ritual". Idioma sem configuração própria usa
/// "simple", que só separa as palavras, sem reduzi-las à raiz.
/// </summary>
public static class DicionarioDeBusca
{
    public const string Simples = "simple";

    // Só configurações que já vêm com o PostgreSQL.
    private static readonly Dictionary<string, string> PorIdioma = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pt"] = "portuguese",
        ["en"] = "english",
        ["es"] = "spanish",
        ["fr"] = "french",
        ["de"] = "german",
        ["it"] = "italian",
    };

    /// <summary>Recebe um código como pt-BR e usa só o idioma (pt).</summary>
    public static string De(string idioma)
    {
        var principal = idioma.Split('-', 2)[0];
        return PorIdioma.GetValueOrDefault(principal, Simples);
    }
}
