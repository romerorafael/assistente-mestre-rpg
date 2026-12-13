using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Testes;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.UnitTests.Biblioteca;

/// <summary>
/// O programa auxiliar de verdade (ADR 0018). Ele só existe no Windows, onde a compilação
/// da API o compila; nos outros sistemas, só o caso sem auxiliar roda.
/// </summary>
public sealed class OcrPorProcessoTests
{
    private static OcrPorProcesso Leitor(string? executavel) => new(
        Options.Create(new BibliotecaOpcoes { Ocr = new OcrOpcoes { Executavel = executavel, SegundosPorPagina = 30 } }),
        new Ambiente(),
        NullLogger<OcrPorProcesso>.Instance);

    /// <summary>O auxiliar compilado mais recente (Debug ou Release); null fora do Windows.</summary>
    private static string? Auxiliar()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !Directory.Exists(Path.Combine(pasta.FullName, "src", "Ocr.Windows")))
        {
            pasta = pasta.Parent;
        }

        var bin = pasta is null ? null : new DirectoryInfo(Path.Combine(pasta.FullName, "src", "Ocr.Windows", "bin"));
        return bin is { Exists: true }
            ? bin.EnumerateFiles("AssistenteMestre.Ocr.Windows.exe", SearchOption.AllDirectories)
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault()?.FullName
            : null;
    }

    private static string AuxiliarOuPula() =>
        Auxiliar() ?? throw Xunit.Sdk.SkipException.ForSkip("O OCR do Windows só existe no Windows.");

    [Theory]
    [InlineData(null)]
    [InlineData("nao-existe/ocr.exe")]
    public async Task SemAuxiliarFicaIndisponivel(string? executavel)
    {
        var lido = await Leitor(executavel).LerAsync(EscaneadoDeTeste.Png(4, 4), "pt-BR", TestContext.Current.CancellationToken);

        Assert.Equal(FalhaDoOcr.Indisponivel, lido.Falha);
    }

    [Fact]
    public async Task IdiomaSemPacoteComImagemGrandeNaoViraErro()
    {
        // O auxiliar sai antes de ler a entrada; com 8 MB, a escrita quebra no meio.
        var imagem = new byte[8 * 1024 * 1024];

        var lido = await Leitor(AuxiliarOuPula()).LerAsync(imagem, "xx-XX", TestContext.Current.CancellationToken);

        Assert.Equal(FalhaDoOcr.IdiomaSemPacote, lido.Falha);
    }

    [Fact]
    public async Task BytesQueNaoSaoImagemSaoImagemInvalida()
    {
        var lido = await Leitor(AuxiliarOuPula()).LerAsync(new byte[1024], "pt-BR", TestContext.Current.CancellationToken);

        Assert.Equal(FalhaDoOcr.ImagemInvalida, lido.Falha);
    }

    private sealed class Ambiente : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testes";
        public string ApplicationName { get; set; } = "Testes";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
