using System.IO.Compression;
using System.Text;
using AssistenteMestre.Api.Features.Biblioteca;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace AssistenteMestre.Api.Testes;

/// <summary>
/// PDFs "escaneados" para os testes do OCR: cada página é uma imagem, sem texto. Nenhuma
/// imagem é versionada. O JPEG é mínimo e leva no comentário interno o texto que o OCR
/// falso deve "ler"; assim cada página tem o seu texto sem um OCR de verdade.
/// </summary>
public static class EscaneadoDeTeste
{
    /// <summary>Uma página por item: com texto, a imagem cobre a página; null, só uma ilustração pequena.</summary>
    public static byte[] Criar(params string?[] textosDoOcr)
    {
        var construtor = new PdfDocumentBuilder();
        foreach (var texto in textosDoOcr)
        {
            var pagina = construtor.AddPage(PageSize.A4);
            if (texto is null)
            {
                pagina.AddJpeg(Jpeg("ilustracao"), new PdfRectangle(100, 100, 250, 300));
            }
            else
            {
                pagina.AddJpeg(Jpeg(texto), new PdfRectangle(0, 0, pagina.PageSize.Width, pagina.PageSize.Height));
            }
        }

        return construtor.Build();
    }

    /// <summary>Uma página escaneada guardada como PNG (o PdfPig a grava comprimida, não como JPEG).</summary>
    public static byte[] ComPng()
    {
        var construtor = new PdfDocumentBuilder();
        var pagina = construtor.AddPage(PageSize.A4);
        pagina.AddPng(Png(4, 4), new PdfRectangle(0, 0, pagina.PageSize.Width, pagina.PageSize.Height));
        return construtor.Build();
    }

    /// <summary>JPEG só com cabeçalhos: o suficiente para o PdfPig ler as dimensões.</summary>
    public static byte[] Jpeg(string comentario, int largura = 100, int altura = 140)
    {
        var texto = Encoding.UTF8.GetBytes(comentario);
        using var jpeg = new MemoryStream();
        jpeg.Write([0xFF, 0xD8]); // início
        jpeg.Write([0xFF, 0xFE, (byte)((texto.Length + 2) >> 8), (byte)((texto.Length + 2) & 0xFF)]); // comentário
        jpeg.Write(texto);
        jpeg.Write([0xFF, 0xC0, 0, 17, 8, (byte)(altura >> 8), (byte)altura, (byte)(largura >> 8), (byte)largura, 3,
            1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1]); // quadro: 8 bits, 3 componentes
        jpeg.Write([0xFF, 0xD9]); // fim
        return jpeg.ToArray();
    }

    /// <summary>O comentário de um JPEG gerado por <see cref="Jpeg"/>; null se não for um.</summary>
    public static string? ComentarioDoJpeg(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 6 || bytes[0] != 0xFF || bytes[1] != 0xD8 || bytes[2] != 0xFF || bytes[3] != 0xFE)
        {
            return null;
        }

        var tamanho = (bytes[4] << 8) + bytes[5] - 2;
        return Encoding.UTF8.GetString(bytes.Slice(6, tamanho));
    }

    /// <summary>PNG cinza de verdade, montado à mão (assinatura, IHDR, IDAT e IEND).</summary>
    public static byte[] Png(int largura, int altura)
    {
        var linhas = new MemoryStream();
        for (var y = 0; y < altura; y++)
        {
            linhas.WriteByte(0); // sem filtro
            linhas.Write(Enumerable.Repeat((byte)0x80, largura * 3).ToArray());
        }

        var comprimido = new MemoryStream();
        using (var zlib = new ZLibStream(comprimido, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(linhas.ToArray());
        }

        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Bloco(png, "IHDR", [.. BigEndian(largura), .. BigEndian(altura), 8, 2, 0, 0, 0]);
        Bloco(png, "IDAT", comprimido.ToArray());
        Bloco(png, "IEND", []);
        return png.ToArray();
    }

    private static void Bloco(Stream png, string tipo, byte[] dados)
    {
        var tipoEDados = Encoding.ASCII.GetBytes(tipo).Concat(dados).ToArray();
        png.Write(BigEndian(dados.Length));
        png.Write(tipoEDados);
        png.Write(BigEndian((int)Crc32(tipoEDados)));
    }

    private static byte[] BigEndian(int valor) => [(byte)(valor >> 24), (byte)(valor >> 16), (byte)(valor >> 8), (byte)valor];

    private static uint Crc32(byte[] dados)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in dados)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}

/// <summary>
/// OCR falso: "lê" o comentário do JPEG de teste. "FALHA:IdiomaSemPacote" (ou outro valor
/// de <see cref="FalhaDoOcr"/>) simula a falha; uma imagem PNG devolve <see cref="TextoDoPng"/>.
/// </summary>
public sealed class LeitorDeImagemFalso : ILeitorDeImagem
{
    public const string TextoDoPng = "Texto lido de uma pagina guardada como PNG pelo OCR falso.";

    private int _chamadas;

    /// <summary>Se preenchida, toda leitura falha assim.</summary>
    public FalhaDoOcr? FalhaFixa { get; set; }

    public int Chamadas => _chamadas;

    public string? UltimoIdioma { get; private set; }

    public Task<TextoDoOcr> LerAsync(ReadOnlyMemory<byte> imagem, string idioma, CancellationToken cancelamento)
    {
        Interlocked.Increment(ref _chamadas);
        UltimoIdioma = idioma;
        if (FalhaFixa is { } fixa)
        {
            return Task.FromResult(TextoDoOcr.Falhou(fixa));
        }

        if (imagem.Span.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]))
        {
            return Task.FromResult(new TextoDoOcr(TextoDoPng, null));
        }

        var comentario = EscaneadoDeTeste.ComentarioDoJpeg(imagem.Span) ?? string.Empty;
        return Task.FromResult(comentario.StartsWith("FALHA:", StringComparison.Ordinal)
            ? TextoDoOcr.Falhou(Enum.Parse<FalhaDoOcr>(comentario["FALHA:".Length..]))
            : new TextoDoOcr(comentario, null));
    }
}
