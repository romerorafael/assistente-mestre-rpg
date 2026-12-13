using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Biblioteca;

public enum FalhaDoOcr
{
    /// <summary>Sem o programa auxiliar (outro sistema, não compilado ou caminho errado).</summary>
    Indisponivel,

    /// <summary>O Windows não tem o pacote de OCR do idioma do livro.</summary>
    IdiomaSemPacote,

    ImagemInvalida,

    /// <summary>Erro inesperado ou tempo esgotado numa página.</summary>
    Erro,
}

/// <summary>Texto lido de uma imagem, ou o motivo de não ter lido.</summary>
public sealed record TextoDoOcr(string Texto, FalhaDoOcr? Falha)
{
    public static TextoDoOcr Falhou(FalhaDoOcr falha) => new(string.Empty, falha);
}

/// <summary>Lê o texto de uma imagem por OCR (ADR 0018). Nos testes, uma implementação falsa.</summary>
public interface ILeitorDeImagem
{
    /// <param name="idioma">O idioma do livro (por exemplo, pt-BR).</param>
    Task<TextoDoOcr> LerAsync(ReadOnlyMemory<byte> imagem, string idioma, CancellationToken cancelamento);
}

/// <summary>
/// Chama o programa auxiliar de OCR do Windows (src/Ocr.Windows): a imagem vai pela
/// entrada padrão e o texto volta pela saída padrão. Nada é gravado em disco, e uma
/// falha do OCR não derruba a API.
/// </summary>
public sealed partial class OcrPorProcesso(
    IOptions<BibliotecaOpcoes> opcoes, IHostEnvironment ambiente, ILogger<OcrPorProcesso> log) : ILeitorDeImagem
{
    // Códigos de saída do auxiliar (src/Ocr.Windows/Program.cs).
    private const int IdiomaIndisponivel = 2;
    private const int ImagemInvalida = 3;

    public async Task<TextoDoOcr> LerAsync(ReadOnlyMemory<byte> imagem, string idioma, CancellationToken cancelamento)
    {
        var configuracao = opcoes.Value.Ocr;
        if (string.IsNullOrWhiteSpace(configuracao.Executavel))
        {
            return TextoDoOcr.Falhou(FalhaDoOcr.Indisponivel);
        }

        var executavel = Path.GetFullPath(configuracao.Executavel, ambiente.ContentRootPath);
        if (!File.Exists(executavel))
        {
            return TextoDoOcr.Falhou(FalhaDoOcr.Indisponivel);
        }

        var inicio = new ProcessStartInfo(executavel)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        inicio.ArgumentList.Add("--idioma");
        inicio.ArgumentList.Add(idioma);

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelamento);
        limite.CancelAfter(TimeSpan.FromSeconds(configuracao.SegundosPorPagina));
        Process processo;
        try
        {
            processo = Process.Start(inicio) ?? throw new Win32Exception();
        }
        catch (Win32Exception e)
        {
            LogNaoIniciou(e);
            return TextoDoOcr.Falhou(FalhaDoOcr.Indisponivel);
        }

        using (processo)
        {
            try
            {
                // A saída é lida ao mesmo tempo que a entrada é escrita: com as duas cheias, o processo travaria.
                var saida = processo.StandardOutput.ReadToEndAsync(limite.Token);
                var erros = processo.StandardError.ReadToEndAsync(limite.Token);
                await EnviarImagemAsync(processo, imagem, limite.Token);
                await processo.WaitForExitAsync(limite.Token);
                var texto = await saida;
                await erros; // só para esvaziar o fluxo; o conteúdo não vai para o log

                return processo.ExitCode switch
                {
                    0 => new TextoDoOcr(texto, null),
                    IdiomaIndisponivel => TextoDoOcr.Falhou(FalhaDoOcr.IdiomaSemPacote),
                    ImagemInvalida => TextoDoOcr.Falhou(FalhaDoOcr.ImagemInvalida),
                    _ => Erro(processo.ExitCode),
                };
            }
            catch (OperationCanceledException) when (!cancelamento.IsCancellationRequested)
            {
                Encerrar(processo);
                LogTempoEsgotado(configuracao.SegundosPorPagina);
                return TextoDoOcr.Falhou(FalhaDoOcr.Erro);
            }
            catch (Exception e) when (e is IOException or InvalidOperationException)
            {
                Encerrar(processo);
                LogFalhou(e);
                return TextoDoOcr.Falhou(FalhaDoOcr.Erro);
            }
            catch (OperationCanceledException)
            {
                Encerrar(processo);
                throw;
            }
        }
    }

    /// <summary>
    /// O auxiliar confere o idioma antes de ler a entrada e, sem o pacote, sai na hora: a
    /// escrita então quebra ("pipe finalizado"). Isso não é erro aqui; quem decide é o
    /// código de saída, lido depois.
    /// </summary>
    private static async Task EnviarImagemAsync(Process processo, ReadOnlyMemory<byte> imagem, CancellationToken cancelamento)
    {
        try
        {
            await processo.StandardInput.BaseStream.WriteAsync(imagem, cancelamento);
            processo.StandardInput.Close();
        }
        catch (IOException)
        {
            // Saiu antes de ler tudo; o código de saída diz o motivo.
        }
    }

    private TextoDoOcr Erro(int codigo)
    {
        LogCodigoInesperado(codigo);
        return TextoDoOcr.Falhou(FalhaDoOcr.Erro);
    }

    private static void Encerrar(Process processo)
    {
        try
        {
            if (!processo.HasExited)
            {
                processo.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // Já terminou.
        }
    }

    // Os logs nunca têm o texto lido nem o nome do livro.
    [LoggerMessage(Level = LogLevel.Warning, Message = "O programa auxiliar de OCR não pôde ser iniciado.")]
    private partial void LogNaoIniciou(Exception erro);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OCR de uma página passou de {Segundos} s e foi interrompido.")]
    private partial void LogTempoEsgotado(int segundos);

    [LoggerMessage(Level = LogLevel.Warning, Message = "O OCR de uma página falhou.")]
    private partial void LogFalhou(Exception erro);

    [LoggerMessage(Level = LogLevel.Warning, Message = "O programa auxiliar de OCR terminou com o código {Codigo}.")]
    private partial void LogCodigoInesperado(int codigo);
}
