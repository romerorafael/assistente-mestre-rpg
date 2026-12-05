using AssistenteMestre.Api.Features.Biblioteca;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.UnitTests.Biblioteca;

public sealed class ArmazenamentoEmDiscoTests : IDisposable
{
    private readonly DirectoryInfo _pasta = Directory.CreateTempSubdirectory("assistente-arquivos-");
    private readonly ArmazenamentoEmDisco _armazenamento;

    public ArmazenamentoEmDiscoTests()
    {
        _armazenamento = new ArmazenamentoEmDisco(Options.Create(new BibliotecaOpcoes { PastaArquivos = _pasta.FullName }));
    }

    [Fact]
    public async Task SalvaLeEExclui()
    {
        await _armazenamento.SalvarAsync("mestre/livro.pdf", new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        using (var lido = new MemoryStream())
        {
            await using var arquivo = _armazenamento.AbrirLeitura("mestre/livro.pdf");
            await arquivo.CopyToAsync(lido, TestContext.Current.CancellationToken);
            Assert.Equal([1, 2, 3], lido.ToArray());
        }

        _armazenamento.Excluir("mestre/livro.pdf");
        Assert.Empty(_pasta.GetFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public void ExcluirComArquivoAbertoFunciona()
    {
        File.WriteAllBytes(Path.Combine(_pasta.FullName, "aberto.pdf"), [1]);

        using var aberto = _armazenamento.AbrirLeitura("aberto.pdf");
        _armazenamento.Excluir("aberto.pdf");

        Assert.False(File.Exists(Path.Combine(_pasta.FullName, "aberto.pdf")));
    }

    [Theory]
    [InlineData("../fora.pdf")]
    [InlineData("a/../../fora.pdf")]
    public void RecusaChaveForaDaPasta(string chave) =>
        Assert.Throws<ArgumentException>(() => _armazenamento.AbrirLeitura(chave));

    public void Dispose() => _pasta.Delete(recursive: true);
}
