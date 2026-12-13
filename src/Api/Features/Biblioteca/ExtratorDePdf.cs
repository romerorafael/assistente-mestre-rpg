using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Exceptions;
using UglyToad.PdfPig.Tokens;

namespace AssistenteMestre.Api.Features.Biblioteca;

/// <param name="LidaPorOcr">O texto veio do OCR da imagem da página, e não do PDF (ADR 0018).</param>
public sealed record PaginaExtraida(int Numero, string Texto, bool TemTexto, bool LidaPorOcr = false);

/// <summary>Imagem de uma página para o OCR.</summary>
/// <param name="Bytes">JPEG ou PNG; vazio quando a página não tem imagem grande ou o formato não é suportado.</param>
/// <param name="TemImagemGrande">A página tem uma imagem que cobre boa parte dela, como num escaneado.</param>
public sealed record ImagemDaPagina(int Numero, byte[]? Bytes, bool TemImagemGrande);

/// <summary>Erro do arquivo, com mensagem que pode ser mostrada ao mestre.</summary>
public sealed class PdfInvalidoException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);

/// <summary>
/// Lê o texto de cada página com o PdfPig. Páginas sem texto (imagens, livro escaneado)
/// são marcadas; a imagem delas pode ir para o OCR (<see cref="ImagensDasPaginas"/>).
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

    /// <summary>
    /// Num escaneado, a página inteira é uma imagem. Abaixo desta fração da área da página,
    /// a imagem é uma ilustração, e não o texto.
    /// </summary>
    public const double AreaMinimaDaImagem = 0.5;

    /// <summary>
    /// A maior imagem de cada página pedida, uma de cada vez: um livro escaneado inteiro
    /// não cabe na memória de uma vez. JPEG vai como está no PDF (decisão 6 da fatia 8); os
    /// outros formatos que o PdfPig decodifica vão como PNG. JBIG2 e CCITT, comuns em
    /// escaneados em preto e branco, podem não ser decodificados e voltam sem bytes.
    /// </summary>
    public static IEnumerable<ImagemDaPagina> ImagensDasPaginas(
        Stream pdf, IEnumerable<int> numeros, CancellationToken cancelamento = default)
    {
        using var documento = PdfDocument.Open(pdf, new ParsingOptions { UseLenientParsing = true });
        foreach (var numero in numeros)
        {
            cancelamento.ThrowIfCancellationRequested();
            yield return ImagemDe(documento.GetPage(numero), numero);
        }
    }

    private static ImagemDaPagina ImagemDe(Page pagina, int numero)
    {
        IPdfImage? maior;
        try
        {
            maior = pagina.GetImages().MaxBy(i => i.BoundingBox.Width * i.BoundingBox.Height);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new ImagemDaPagina(numero, null, TemImagemGrande: false);
        }

        var areaDaPagina = pagina.Width * pagina.Height;
        if (maior is null || areaDaPagina <= 0 || maior.BoundingBox.Width * maior.BoundingBox.Height < areaDaPagina * AreaMinimaDaImagem)
        {
            return new ImagemDaPagina(numero, null, TemImagemGrande: false);
        }

        try
        {
            if (SoJpeg(maior))
            {
                return new ImagemDaPagina(numero, maior.RawBytes.ToArray(), TemImagemGrande: true);
            }

            return new ImagemDaPagina(numero, maior.TryGetPng(out var png) ? png : null, TemImagemGrande: true);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new ImagemDaPagina(numero, null, TemImagemGrande: true);
        }
    }

    /// <summary>Comprimida só com DCT: os bytes já são um arquivo JPEG.</summary>
    private static bool SoJpeg(IPdfImage imagem) =>
        imagem.ImageDictionary.Data.TryGetValue("Filter", out var filtro) && filtro switch
        {
            NameToken nome => nome.Data == "DCTDecode",
            ArrayToken { Data.Count: 1 } lista => lista.Data[0] is NameToken { Data: "DCTDecode" },
            _ => false,
        };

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
