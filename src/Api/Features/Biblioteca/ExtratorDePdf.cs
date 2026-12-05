using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace AssistenteMestre.Api.Features.Biblioteca;

public sealed record PaginaExtraida(int Numero, string Texto, bool TemTexto);

/// <summary>Erro do arquivo, com mensagem que pode ser mostrada ao mestre.</summary>
public sealed class PdfInvalidoException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);

/// <summary>
/// Lê o texto de cada página com o PdfPig. Páginas sem texto (imagens, livro escaneado)
/// são marcadas para ficar fora da consulta; o OCR fica para a fatia 8.
/// </summary>
public static class ExtratorDePdf
{
    /// <summary>
    /// Abaixo disso a página conta como sem texto: uma ilustração com só o número
    /// da página ou uma legenda curta não serve para a consulta.
    /// </summary>
    public const int LetrasMinimas = 20;

    /// <summary>Protege contra arquivos montados para consumir CPU e memória.</summary>
    public const int MaximoDePaginas = 3000;

    public static IReadOnlyList<PaginaExtraida> Extrair(Stream pdf, CancellationToken cancelamento = default)
    {
        PdfDocument documento;
        try
        {
            documento = PdfDocument.Open(pdf, new ParsingOptions { UseLenientParsing = true });
        }
        catch (PdfDocumentEncryptedException e)
        {
            throw new PdfInvalidoException("O PDF está protegido por senha.", e);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new PdfInvalidoException("O arquivo não pôde ser lido como PDF.", e);
        }

        using (documento)
        {
            if (documento.NumberOfPages == 0)
            {
                throw new PdfInvalidoException("O PDF não tem páginas.");
            }

            if (documento.NumberOfPages > MaximoDePaginas)
            {
                throw new PdfInvalidoException($"O PDF tem mais de {MaximoDePaginas} páginas.");
            }

            var paginas = new List<PaginaExtraida>(documento.NumberOfPages);
            for (var numero = 1; numero <= documento.NumberOfPages; numero++)
            {
                cancelamento.ThrowIfCancellationRequested();
                string texto;
                try
                {
                    texto = Limpar(ContentOrderTextExtractor.GetText(documento.GetPage(numero)));
                }
                catch (Exception e)
                {
                    throw new PdfInvalidoException($"Não foi possível ler a página {numero} do PDF.", e);
                }

                paginas.Add(new PaginaExtraida(numero, texto, TemTexto(texto)));
            }

            return paginas;
        }
    }

    public static bool TemTexto(string texto) => texto.Count(char.IsLetter) >= LetrasMinimas;

    /// <summary>
    /// Tira caracteres de controle (o PostgreSQL recusa \0 em colunas de texto),
    /// padroniza as quebras de linha e apara as pontas.
    /// </summary>
    public static string Limpar(string texto)
    {
        var limpo = new StringBuilder(texto.Length);
        foreach (var c in texto.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n'))
        {
            if (c is '\n' or '\t' || !char.IsControl(c))
            {
                limpo.Append(c);
            }
        }

        return limpo.ToString().Trim();
    }
}
