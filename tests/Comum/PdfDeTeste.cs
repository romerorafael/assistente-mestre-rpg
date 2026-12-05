using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace AssistenteMestre.Api.Testes;

/// <summary>
/// Gera PDFs em memória para os testes: nenhum PDF é versionado e o conteúdo é
/// texto próprio, sem material de livros. Só ASCII: a fonte padrão (Helvetica) do
/// escritor do PdfPig não tem letras acentuadas; acentos são conferidos com o livro real.
/// </summary>
public static class PdfDeTeste
{
    public const string TextoPadrao = "Regra de exemplo: a criatura ganha um ponto de acao por turno.";

    /// <summary>Uma página por item; null gera uma página sem texto (só um desenho).</summary>
    public static byte[] Criar(params string?[] paginas)
    {
        var construtor = new PdfDocumentBuilder();
        var fonte = construtor.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var texto in paginas)
        {
            var pagina = construtor.AddPage(PageSize.A4);
            if (texto is null)
            {
                pagina.DrawRectangle(new PdfPoint(50, 50), 400, 600);
                continue;
            }

            var y = 780.0;
            foreach (var linha in texto.Split('\n'))
            {
                pagina.AddText(linha, 11, new PdfPoint(50, y), fonte);
                y -= 16;
            }
        }

        return construtor.Build();
    }
}
