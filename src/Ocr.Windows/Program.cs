using System.Text;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

// Programa auxiliar de OCR (ADR 0018). Contrato com a API:
//   --idioma <tag> [--fator <n>]  lê a imagem (JPEG, PNG, BMP, TIFF) da entrada padrão
//                                 e escreve o texto em UTF-8 na saída padrão;
//   --idiomas                     lista os idiomas de OCR instalados, um por linha.
// Códigos de saída: 0 certo; 1 uso errado; 2 idioma sem pacote de OCR; 3 imagem inválida.
// Nada é gravado em disco e nada do texto vai para o log.

const int UsoErrado = 1;
const int IdiomaIndisponivel = 2;
const int ImagemInvalida = 3;

// Uma página escaneada tem poucos MB; o teto barra uma entrada absurda.
const int MaximoDeBytes = 64 * 1024 * 1024;

Console.OutputEncoding = new UTF8Encoding(false);

if (args is ["--idiomas"])
{
    foreach (var idioma in OcrEngine.AvailableRecognizerLanguages)
    {
        Console.WriteLine(idioma.LanguageTag);
    }

    return 0;
}

if (!LerArgumentos(args, out var tag, out var fator))
{
    Console.Error.WriteLine("Uso: --idioma <tag> [--fator <1 a 4>] < imagem   ou   --idiomas");
    return UsoErrado;
}

var motor = CriarMotor(tag);
if (motor is null)
{
    Console.Error.WriteLine("Idioma sem pacote de OCR do Windows.");
    return IdiomaIndisponivel;
}

byte[] bytes;
using (var memoria = new MemoryStream())
{
    await Console.OpenStandardInput().CopyToAsync(memoria);
    if (memoria.Length is 0 or > MaximoDeBytes)
    {
        Console.Error.WriteLine("Imagem vazia ou grande demais.");
        return ImagemInvalida;
    }

    bytes = memoria.ToArray();
}

SoftwareBitmap imagem;
try
{
    imagem = await DecodificarAsync(bytes, fator);
}
catch (Exception e) when (e is ArgumentException or System.Runtime.InteropServices.COMException)
{
    Console.Error.WriteLine("Imagem inválida.");
    return ImagemInvalida;
}

using (imagem)
{
    var resultado = await motor.RecognizeAsync(imagem);
    Console.Out.Write(string.Join('\n', resultado.Lines.Select(l => l.Text)));
}

return 0;

static bool LerArgumentos(string[] args, out string tag, out double fator)
{
    tag = string.Empty;
    fator = 2;
    for (var i = 0; i + 1 < args.Length; i += 2)
    {
        switch (args[i])
        {
            case "--idioma":
                tag = args[i + 1];
                break;
            case "--fator" when double.TryParse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture, out var f) && f is >= 1 and <= 4:
                fator = f;
                break;
            default:
                return false;
        }
    }

    return args.Length % 2 == 0 && Language.IsWellFormed(tag);
}

// O idioma exato (pt-BR) ou, sem ele, outro instalado da mesma língua (pt-PT lido com pt-BR).
static OcrEngine? CriarMotor(string tag)
{
    var exato = OcrEngine.TryCreateFromLanguage(new Language(tag));
    if (exato is not null)
    {
        return exato;
    }

    var lingua = tag.Split('-')[0];
    var parecido = OcrEngine.AvailableRecognizerLanguages
        .FirstOrDefault(l => l.LanguageTag.Split('-')[0].Equals(lingua, StringComparison.OrdinalIgnoreCase));
    return parecido is null ? null : OcrEngine.TryCreateFromLanguage(parecido);
}

// Amplia com interpolação Fant: na medição da fatia 8, 2x deu o melhor resultado num
// escaneado de cerca de 100 dpi. O tamanho final respeita o limite do motor de OCR.
static async Task<SoftwareBitmap> DecodificarAsync(byte[] bytes, double fator)
{
    using var fluxo = new InMemoryRandomAccessStream();
    using (var escritor = new DataWriter(fluxo))
    {
        escritor.WriteBytes(bytes);
        await escritor.StoreAsync();
        escritor.DetachStream();
    }

    fluxo.Seek(0);
    var decodificador = await BitmapDecoder.CreateAsync(fluxo);
    var maior = Math.Max(decodificador.PixelWidth, decodificador.PixelHeight);
    fator = Math.Min(fator, (double)OcrEngine.MaxImageDimension / maior);
    var transformacao = new BitmapTransform
    {
        ScaledWidth = (uint)Math.Max(1, decodificador.PixelWidth * fator),
        ScaledHeight = (uint)Math.Max(1, decodificador.PixelHeight * fator),
        InterpolationMode = BitmapInterpolationMode.Fant,
    };
    return await decodificador.GetSoftwareBitmapAsync(
        BitmapPixelFormat.Bgra8,
        BitmapAlphaMode.Premultiplied,
        transformacao,
        ExifOrientationMode.RespectExifOrientation,
        ColorManagementMode.DoNotColorManage);
}
