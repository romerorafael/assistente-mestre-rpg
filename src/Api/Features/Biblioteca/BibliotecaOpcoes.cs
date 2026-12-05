namespace AssistenteMestre.Api.Features.Biblioteca;

public sealed class BibliotecaOpcoes
{
    public const string Secao = "Biblioteca";

    /// <summary>Pasta dos PDFs, fora do Git. Vazia: pasta de dados do usuário no sistema.</summary>
    public string? PastaArquivos { get; set; }

    public long TamanhoMaximoBytes { get; set; } = 200L * 1024 * 1024;

    public int LivrosPorMestre { get; set; } = 10;

    /// <summary>Intervalo de segurança para olhar a fila; o envio já acorda o processador.</summary>
    public int SegundosEntreVerificacoes { get; set; } = 30;
}
