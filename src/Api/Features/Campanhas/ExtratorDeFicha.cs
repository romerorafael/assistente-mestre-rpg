using System.Text;
using System.Text.RegularExpressions;
using AssistenteMestre.Api.Features.Biblioteca;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;
using UglyToad.PdfPig.AcroForms;
using UglyToad.PdfPig.AcroForms.Fields;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace AssistenteMestre.Api.Features.Campanhas;

public enum FormatoDaFicha
{
    Docx,
    Pdf,
}

/// <summary>Texto lido de um arquivo de ficha, para o mestre revisar antes de salvar (regra 10).</summary>
/// <param name="Cortado">O texto passou do tamanho da ficha e foi cortado no fim.</param>
/// <param name="CamposDoFormulario">Campos preenchidos de um PDF de formulário, acrescentados ao fim.</param>
public sealed record FichaExtraida(string Texto, FormatoDaFicha Formato, bool Cortado, int CamposDoFormulario);

/// <summary>Erro do arquivo, com mensagem que pode ser mostrada ao mestre.</summary>
public sealed class FichaInvalidaException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);

/// <summary>
/// Lê o texto de uma ficha em DOCX ou PDF, só em memória: o arquivo não é guardado
/// (decisão 3 da fatia 8). Nada aqui é específico de um RPG: o resultado é texto livre.
/// </summary>
public static partial class ExtratorDeFicha
{
    /// <summary>Uma ficha é pequena; o limite também barra um zip montado para crescer ao ser aberto.</summary>
    public const long TamanhoMaximoBytes = 5L * 1024 * 1024;

    /// <summary>Ficha com mais páginas que isso provavelmente é um livro enviado no lugar errado.</summary>
    public const int MaximoDePaginasPdf = 30;

    /// <summary>
    /// Teto de caracteres de uma parte do DOCX ao ser aberta. Um document.xml de 5 MB
    /// comprimido pode ter centenas de MB; este teto para a leitura antes disso.
    /// </summary>
    private const long MaximoDeCaracteresNaParte = 20_000_000;

    /// <summary>
    /// Pela assinatura, nunca pela extensão ou pelo tipo, que vêm do cliente.
    /// Null quando não é DOCX nem PDF.
    /// </summary>
    /// <exception cref="FichaInvalidaException">Arquivo do Word antigo (.doc).</exception>
    public static FormatoDaFicha? Identificar(ReadOnlySpan<byte> inicio)
    {
        if (inicio.IndexOf("%PDF-"u8) >= 0)
        {
            return FormatoDaFicha.Pdf;
        }

        if (inicio.StartsWith("PK\u0003\u0004"u8))
        {
            return FormatoDaFicha.Docx;
        }

        // Formato composto da Microsoft: .doc antigo ou DOCX protegido por senha.
        if (inicio.StartsWith((ReadOnlySpan<byte>)[0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]))
        {
            throw new FichaInvalidaException(
                "Arquivo do Word antigo (.doc) ou protegido por senha. Salve como DOCX, sem senha, ou como PDF.");
        }

        return null;
    }

    /// <param name="arquivo">Precisa permitir voltar ao início (o DOCX é um zip).</param>
    public static FichaExtraida Extrair(Stream arquivo, FormatoDaFicha formato, CancellationToken cancelamento = default)
    {
        var (texto, campos) = formato == FormatoDaFicha.Pdf
            ? LerPdf(arquivo, cancelamento)
            : (LerDocx(arquivo, cancelamento), 0);

        texto = LinhasVaziasRepetidas().Replace(ExtratorDePdf.Limpar(texto), "\n\n");
        if (!ExtratorDePdf.TemTexto(texto))
        {
            throw new FichaInvalidaException(formato == FormatoDaFicha.Pdf
                ? "O PDF não tem texto legível. Se for uma ficha escaneada ou uma foto, digite a ficha."
                : "O documento não tem texto legível.");
        }

        var cortado = texto.Length > Personagem.TamanhoMaximoFicha;
        if (cortado)
        {
            texto = texto[..Personagem.TamanhoMaximoFicha].TrimEnd();
        }

        return new FichaExtraida(texto, formato, cortado, campos);
    }

    private static string LerDocx(Stream arquivo, CancellationToken cancelamento)
    {
        WordprocessingDocument documento;
        try
        {
            documento = WordprocessingDocument.Open(
                arquivo, isEditable: false, new OpenSettings { MaxCharactersInPart = MaximoDeCaracteresNaParte });
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new FichaInvalidaException("O arquivo não pôde ser lido como DOCX.", e);
        }

        using (documento)
        {
            try
            {
                var corpo = documento.MainDocumentPart?.Document?.Body
                    ?? throw new FichaInvalidaException("O DOCX não tem conteúdo.");
                var texto = new StringBuilder();
                EscreverBlocos(corpo.ChildElements, texto, cancelamento);
                return texto.ToString();
            }
            catch (Exception e) when (e is not (OperationCanceledException or FichaInvalidaException))
            {
                // Inclui o teto de caracteres da parte: um zip que cresce demais ao abrir.
                throw new FichaInvalidaException("O arquivo não pôde ser lido como DOCX.", e);
            }
        }
    }

    /// <summary>Parágrafos viram linhas; tabelas viram colunas alinhadas (ver <see cref="EscreverTabela"/>).</summary>
    private static void EscreverBlocos(IEnumerable<OpenXmlElement> blocos, StringBuilder texto, CancellationToken cancelamento)
    {
        foreach (var bloco in blocos)
        {
            cancelamento.ThrowIfCancellationRequested();
            switch (bloco)
            {
                case Paragraph paragrafo:
                    texto.Append(TextoDoParagrafo(paragrafo)).Append('\n');
                    break;
                case Table tabela:
                    EscreverTabela(tabela, texto);
                    break;
                case SdtBlock controle:
                    // Controle de conteúdo (campo de formulário do Word) com parágrafos ou tabelas dentro.
                    EscreverBlocos(controle.SdtContentBlock?.ChildElements ?? [], texto, cancelamento);
                    break;
            }
        }
    }

    /// <summary>Acima disso a coluna não é alinhada: uma célula longa empurraria a tabela toda.</summary>
    private const int LarguraMaximaAlinhada = 30;

    /// <summary>
    /// Cada linha da tabela vira uma linha de texto, com as células completadas com espaços até
    /// a largura da coluna: na fonte monoespaçada da ficha, as colunas ficam alinhadas. Com
    /// tabulação, "Vigor" e "Presença" caíam em colunas diferentes.
    /// </summary>
    private static void EscreverTabela(Table tabela, StringBuilder texto)
    {
        var linhas = tabela.Elements<TableRow>()
            .Select(linha => linha.Elements<TableCell>()
                .Select(c => string.Join(' ', c.Descendants<Paragraph>().Select(TextoDoParagrafo).Where(t => t.Length > 0))
                    .Replace('\t', ' ').Replace('\n', ' ').Trim())
                .ToArray())
            .ToList();
        var colunas = linhas.Count == 0 ? 0 : linhas.Max(l => l.Length);
        var larguras = Enumerable.Range(0, colunas)
            .Select(i => Math.Min(LarguraMaximaAlinhada, linhas.Max(l => i < l.Length ? l[i].Length : 0)))
            .ToArray();

        foreach (var celulas in linhas)
        {
            var linha = new StringBuilder();
            for (var i = 0; i < celulas.Length; i++)
            {
                linha.Append(celulas[i].PadRight(larguras[i])).Append("  ");
            }

            texto.Append(linha.ToString().TrimEnd()).Append('\n');
        }

        texto.Append('\n');
    }

    private static string TextoDoParagrafo(Paragraph paragrafo)
    {
        var texto = new StringBuilder();
        foreach (var elemento in paragrafo.Descendants())
        {
            switch (elemento)
            {
                // Texto de uma caixa de texto aparece no parágrafo que a contém.
                case Text t:
                    texto.Append(t.Text);
                    break;
                case TabChar:
                    texto.Append('\t');
                    break;
                case Break or CarriageReturn:
                    texto.Append('\n');
                    break;
            }
        }

        return texto.ToString().TrimEnd();
    }

    private static (string Texto, int Campos) LerPdf(Stream arquivo, CancellationToken cancelamento)
    {
        PdfDocument documento;
        try
        {
            documento = PdfDocument.Open(arquivo, new ParsingOptions { UseLenientParsing = true });
        }
        catch (PdfDocumentEncryptedException e)
        {
            throw new FichaInvalidaException("O PDF está protegido por senha.", e);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new FichaInvalidaException("O arquivo não pôde ser lido como PDF.", e);
        }

        using (documento)
        {
            if (documento.NumberOfPages == 0)
            {
                throw new FichaInvalidaException("O PDF não tem páginas.");
            }

            if (documento.NumberOfPages > MaximoDePaginasPdf)
            {
                throw new FichaInvalidaException(
                    $"O PDF tem mais de {MaximoDePaginasPdf} páginas. Livros vão para a biblioteca.");
            }

            try
            {
                var texto = new StringBuilder();
                for (var numero = 1; numero <= documento.NumberOfPages; numero++)
                {
                    cancelamento.ThrowIfCancellationRequested();
                    var pagina = ContentOrderTextExtractor.GetText(documento.GetPage(numero)).Trim();
                    if (pagina.Length > 0)
                    {
                        texto.Append(pagina).Append("\n\n");
                    }
                }

                var campos = CamposPreenchidos(documento);
                if (campos.Count > 0)
                {
                    texto.Append("Campos preenchidos:\n");
                    foreach (var (nome, valor) in campos)
                    {
                        texto.Append(nome).Append(": ").Append(valor).Append('\n');
                    }
                }

                return (texto.ToString(), campos.Count);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                throw new FichaInvalidaException("Não foi possível ler o PDF.", e);
            }
        }
    }

    /// <summary>
    /// Num PDF de formulário que não foi "achatado", o que o jogador digitou fica nos campos,
    /// fora do texto da página. Vão na ordem da página, de cima para baixo e da esquerda para a direita.
    /// </summary>
    private static List<(string Nome, string Valor)> CamposPreenchidos(PdfDocument documento)
    {
        if (!documento.TryGetForm(out var formulario))
        {
            return [];
        }

        return formulario.GetFields()
            .Select(campo => (Campo: campo, Valor: ValorDoCampo(campo)))
            .Where(c => !string.IsNullOrWhiteSpace(c.Valor))
            .OrderBy(c => c.Campo.PageNumber ?? int.MaxValue)
            .ThenByDescending(c => c.Campo.Bounds?.Top ?? 0)
            .ThenBy(c => c.Campo.Bounds?.Left ?? 0)
            .Select(c => (NomeDoCampo(c.Campo), c.Valor!.Replace('\r', '\n').Trim()))
            .ToList();
    }

    private static string? ValorDoCampo(AcroFieldBase campo) => campo switch
    {
        AcroTextField texto => texto.Value,
        AcroCheckboxField caixa => caixa.IsChecked ? "marcado" : null,
        AcroComboBoxField lista => string.Join(", ", lista.SelectedOptions),
        AcroListBoxField lista => string.Join(", ", lista.SelectedOptions),
        _ => null,
    };

    /// <summary>A dica do campo costuma ser legível ("Força"); o nome interno, nem sempre ("Text12").</summary>
    private static string NomeDoCampo(AcroFieldBase campo)
    {
        var nome = campo.Information?.AlternateName;
        if (string.IsNullOrWhiteSpace(nome))
        {
            nome = campo.Information?.PartialName;
        }

        return string.IsNullOrWhiteSpace(nome) ? "Campo" : nome.Replace('\n', ' ').Trim();
    }

    [GeneratedRegex(@"\n[ \t]*\n(?:[ \t]*\n)+")]
    private static partial Regex LinhasVaziasRepetidas();
}
