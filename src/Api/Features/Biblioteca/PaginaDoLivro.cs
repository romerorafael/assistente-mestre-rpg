namespace AssistenteMestre.Api.Features.Biblioteca;

/// <summary>
/// Texto de uma página do PDF. A página do PDF é a referência (ADR 0014); a impressa
/// é opcional e, por ora, fica vazia: os livros de teste não trazem rótulos de página.
/// </summary>
public sealed class PaginaDoLivro
{
    public const int TamanhoMaximoNumeroImpresso = 20;

    public Guid LivroId { get; private set; }

    /// <summary>Página do arquivo PDF, começando em 1.</summary>
    public int Numero { get; private set; }

    public string? NumeroImpresso { get; private set; }
    public string Texto { get; private set; }

    /// <summary>Página sem texto (provavelmente imagem): fica fora da consulta.</summary>
    public bool TemTexto { get; private set; }

    /// <summary>O texto veio do OCR da imagem (ADR 0018): pode ter erros, e a tela pede para conferir.</summary>
    public bool LidaPorOcr { get; private set; }

    private PaginaDoLivro()
    {
        Texto = string.Empty;
    }

    public PaginaDoLivro(Guid livroId, int numero, string texto, bool temTexto, bool lidaPorOcr = false)
    {
        LivroId = livroId;
        Numero = numero;
        Texto = texto;
        TemTexto = temTexto;
        LidaPorOcr = lidaPorOcr;
    }
}
