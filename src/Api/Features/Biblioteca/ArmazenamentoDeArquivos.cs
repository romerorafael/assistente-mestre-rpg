using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Biblioteca;

/// <summary>
/// Onde ficam os PDFs. Hoje é o disco do notebook (ADR 0009); a interface deixa a
/// porta aberta para outro armazenamento se o sistema um dia for publicado.
/// </summary>
public interface IArmazenamentoDeArquivos
{
    Task SalvarAsync(string chave, Stream conteudo, CancellationToken cancelamento);

    Stream AbrirLeitura(string chave);

    void Excluir(string chave);

    /// <summary>Apaga a pasta inteira de um mestre (exclusão da conta). Sem pasta, não faz nada.</summary>
    void ExcluirDoMestre(Guid mestreId);
}

public sealed class ArmazenamentoEmDisco : IArmazenamentoDeArquivos
{
    private readonly string _raiz;

    public ArmazenamentoEmDisco(IOptions<BibliotecaOpcoes> opcoes)
    {
        _raiz = Path.GetFullPath(opcoes.Value.PastaArquivos is { Length: > 0 } pasta
            ? pasta
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AssistenteMestre",
                "arquivos"));
    }

    public async Task SalvarAsync(string chave, Stream conteudo, CancellationToken cancelamento)
    {
        var destino = CaminhoDe(chave);
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);

        // Grava num arquivo temporário e renomeia no fim: quem lê nunca vê um PDF pela metade.
        var parcial = destino + ".parcial";
        try
        {
            await using (var arquivo = new FileStream(parcial, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await conteudo.CopyToAsync(arquivo, cancelamento);
            }

            File.Move(parcial, destino, overwrite: true);
        }
        catch
        {
            File.Delete(parcial);
            throw;
        }
    }

    // FileShare.Delete: no Windows, permite excluir o livro enquanto ele é processado.
    public Stream AbrirLeitura(string chave) =>
        new FileStream(CaminhoDe(chave), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920);

    public void Excluir(string chave) => File.Delete(CaminhoDe(chave));

    public void ExcluirDoMestre(Guid mestreId)
    {
        // Mesmo formato de Livro.ChaveDe: a pasta do mestre é o id dele, sem traços.
        var pasta = CaminhoDe(mestreId.ToString("N"));
        if (Directory.Exists(pasta))
        {
            Directory.Delete(pasta, recursive: true);
        }
    }

    /// <summary>Recusa chaves que sairiam da pasta raiz (por exemplo, com "..").</summary>
    private string CaminhoDe(string chave)
    {
        var caminho = Path.GetFullPath(Path.Combine(_raiz, chave));
        if (!caminho.StartsWith(_raiz + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Chave de arquivo fora da pasta da biblioteca.", nameof(chave));
        }

        return caminho;
    }
}
