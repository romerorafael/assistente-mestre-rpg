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

    public OcrOpcoes Ocr { get; set; } = new();
}

/// <summary>OCR das páginas sem texto (ADR 0018).</summary>
public sealed class OcrOpcoes
{
    /// <summary>
    /// Caminho do programa auxiliar (src/Ocr.Windows), absoluto ou relativo à pasta da API.
    /// Vazio: sem OCR, e as páginas sem texto continuam fora da consulta, com aviso.
    /// </summary>
    public string? Executavel { get; set; }

    /// <summary>Tempo limite por página; na medição, uma página levou cerca de 1 s.</summary>
    public int SegundosPorPagina { get; set; } = 60;
}
