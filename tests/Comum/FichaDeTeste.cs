using System.Globalization;
using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace AssistenteMestre.Api.Testes;

/// <summary>
/// Gera fichas em memória para os testes: nenhum arquivo é versionado e o conteúdo é
/// texto próprio, de nenhum RPG em particular.
/// </summary>
public static class FichaDeTeste
{
    /// <summary>DOCX com os blocos dados, na ordem: parágrafos, tabelas e controles de conteúdo.</summary>
    public static byte[] Docx(params OpenXmlElement[] blocos)
    {
        using var memoria = new MemoryStream();
        using (var documento = WordprocessingDocument.Create(memoria, WordprocessingDocumentType.Document))
        {
            var principal = documento.AddMainDocumentPart();
            principal.Document = new Document(new Body(blocos));
        }

        return memoria.ToArray();
    }

    public static Paragraph Paragrafo(params string[] partes)
    {
        // Cada parte vira um trecho (run); "\t" e "\n" viram tabulação e quebra do Word.
        var paragrafo = new Paragraph();
        foreach (var parte in partes)
        {
            var trecho = new Run();
            switch (parte)
            {
                case "\t":
                    trecho.Append(new TabChar());
                    break;
                case "\n":
                    trecho.Append(new Break());
                    break;
                default:
                    trecho.Append(new Text(parte) { Space = SpaceProcessingModeValues.Preserve });
                    break;
            }

            paragrafo.Append(trecho);
        }

        return paragrafo;
    }

    public static Table Tabela(params string[][] linhas) =>
        new(linhas.Select(linha => new TableRow(linha.Select(celula => new TableCell(Paragrafo(celula))))));

    /// <summary>Controle de conteúdo do Word (o "campo de formulário" moderno).</summary>
    public static SdtBlock Controle(params OpenXmlElement[] blocos) => new(new SdtContentBlock(blocos));

    /// <summary>
    /// DOCX cujo document.xml tem <paramref name="letras"/> letras num parágrafo: pequeno
    /// comprimido, enorme aberto. Escrito em fluxo, sem montar a string inteira.
    /// </summary>
    public static byte[] DocxQueCresceAoAbrir(int letras)
    {
        var pequeno = Docx(Paragrafo("x"));
        using var memoria = new MemoryStream();
        memoria.Write(pequeno);
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Update, leaveOpen: true))
        {
            zip.GetEntry("word/document.xml")!.Delete();
            using var escritor = new StreamWriter(zip.CreateEntry("word/document.xml", CompressionLevel.SmallestSize).Open(), new UTF8Encoding(false));
            escritor.Write("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>");
            var bloco = new string('a', 64 * 1024);
            for (var escritas = 0; escritas < letras; escritas += bloco.Length)
            {
                escritor.Write(bloco);
            }

            escritor.Write("</w:t></w:r></w:p></w:body></w:document>");
        }

        return memoria.ToArray();
    }

    /// <summary>
    /// PDF de formulário com um texto na página e campos preenchidos fora dele: um campo de
    /// texto com dica, outro só com o nome interno, uma caixa marcada e outra desmarcada.
    /// Montado à mão porque o escritor do PdfPig não cria formulários.
    /// </summary>
    public static byte[] PdfDeFormulario()
    {
        const string conteudo = "BT /F1 12 Tf 50 750 Td (Ficha do personagem de teste) Tj ET";
        string[] objetos =
        [
            "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R 5 0 R 8 0 R 9 0 R] >> >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 6 0 R "
                + "/Resources << /Font << /F1 7 0 R >> >> /Annots [4 0 R 5 0 R 8 0 R 9 0 R] >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (campo1) /TU (Vigor) /V (3) /Rect [100 600 200 620] /P 3 0 R >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (Apelido) /V (Garra) /Rect [100 700 200 720] /P 3 0 R >>",
            $"<< /Length {conteudo.Length} >>\nstream\n{conteudo}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            "<< /Type /Annot /Subtype /Widget /FT /Btn /T (Marcada) /V /Sim /AS /Sim "
                + "/AP << /N << /Sim 10 0 R /Off 10 0 R >> >> /Rect [100 500 120 520] /P 3 0 R >>",
            "<< /Type /Annot /Subtype /Widget /FT /Btn /T (Desmarcada) /V /Off /AS /Off "
                + "/AP << /N << /Sim 10 0 R /Off 10 0 R >> >> /Rect [100 400 120 420] /P 3 0 R >>",
            "<< /Length 0 >>\nstream\n\nendstream",
        ];

        var pdf = new StringBuilder("%PDF-1.7\n");
        var posicoes = new List<int>();
        for (var i = 0; i < objetos.Length; i++)
        {
            posicoes.Add(pdf.Length);
            pdf.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objetos[i]}\nendobj\n");
        }

        var xref = pdf.Length;
        pdf.Append(CultureInfo.InvariantCulture, $"xref\n0 {objetos.Length + 1}\n0000000000 65535 f \n");
        foreach (var posicao in posicoes)
        {
            pdf.Append(CultureInfo.InvariantCulture, $"{posicao:D10} 00000 n \n");
        }

        pdf.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objetos.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }
}
