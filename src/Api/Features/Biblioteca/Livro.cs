namespace AssistenteMestre.Api.Features.Biblioteca;

public enum SituacaoLivro
{
    Pendente,
    Processando,
    Concluido,
    Falhou,
}

/// <summary>
/// PDF enviado por um mestre. O arquivo fica no armazenamento (ADR 0009); aqui ficam
/// os dados para exibir e a situação do processamento, que funciona também como fila.
/// </summary>
public sealed class Livro
{
    public const int TamanhoMaximoTitulo = 200;
    public const int TamanhoMaximoSistema = 100;
    public const int TamanhoMaximoEdicao = 50;
    public const int TamanhoMaximoIdioma = 20;
    public const int TamanhoMaximoNomeArquivo = 260;
    public const int TamanhoMaximoErro = 500;
    public const int TamanhoMaximoModelo = 100;

    /// <summary>
    /// Um PDF que derruba o processo seria retomado a cada reinício, para sempre.
    /// Depois deste número de tentativas, o livro é marcado como falho.
    /// </summary>
    public const int MaximoDeTentativas = 3;

    /// <summary>A partir desta proporção de páginas sem texto, o PDF parece escaneado.</summary>
    public const double ProporcaoParaEscaneado = 0.5;

    public Guid Id { get; private set; }
    public Guid MestreId { get; private set; }
    public string Titulo { get; private set; }
    public string? Sistema { get; private set; }
    public string? Edicao { get; private set; }
    public string Idioma { get; private set; }

    /// <summary>Nome original, só para exibição: no disco o arquivo usa os GUIDs.</summary>
    public string NomeArquivo { get; private set; }

    public long TamanhoBytes { get; private set; }
    public SituacaoLivro Situacao { get; private set; }
    public string? Erro { get; private set; }
    public int Tentativas { get; private set; }
    public int? TotalPaginas { get; private set; }
    public int? PaginasSemTexto { get; private set; }
    public DateTimeOffset EnviadoEm { get; private set; }
    public DateTimeOffset? ProcessadoEm { get; private set; }

    /// <summary>
    /// Modelo que gerou os vetores dos trechos. Vazio: os trechos ainda não foram criados.
    /// Diferente do modelo configurado: o livro é indexado de novo, porque vetores de
    /// modelos diferentes não se comparam.
    /// </summary>
    public string? ModeloDosVetores { get; private set; }

    /// <summary>Quando todos os trechos ganharam vetor.</summary>
    public DateTimeOffset? IndexadoEm { get; private set; }

    /// <summary>Falha inesperada na indexação; o livro sai da fila até ser enviado de novo.</summary>
    public string? ErroDaIndexacao { get; private set; }

    // Usado pelo EF Core ao ler do banco.
    private Livro()
    {
        Titulo = string.Empty;
        Idioma = string.Empty;
        NomeArquivo = string.Empty;
    }

    public static Livro Criar(
        Guid mestreId,
        string titulo,
        string? sistema,
        string? edicao,
        string idioma,
        string nomeArquivo,
        long tamanhoBytes,
        DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(agora),
        MestreId = mestreId,
        Titulo = titulo.Trim(),
        Sistema = Vazio(sistema),
        Edicao = Vazio(edicao),
        Idioma = idioma.Trim(),
        NomeArquivo = NomeDeExibicao(nomeArquivo),
        TamanhoBytes = tamanhoBytes,
        Situacao = SituacaoLivro.Pendente,
        EnviadoEm = agora,
    };

    /// <summary>Chave do arquivo no armazenamento, derivada só de GUIDs.</summary>
    public string ChaveDoArquivo => ChaveDe(MestreId, Id);

    public static string ChaveDe(Guid mestreId, Guid livroId) => $"{mestreId:N}/{livroId:N}.pdf";

    public bool PareceEscaneado =>
        TotalPaginas is > 0 && PaginasSemTexto >= TotalPaginas * ProporcaoParaEscaneado;

    public bool ExcedeuTentativas => Tentativas > MaximoDeTentativas;

    public void Concluir(int totalPaginas, int paginasSemTexto, DateTimeOffset agora)
    {
        Situacao = SituacaoLivro.Concluido;
        TotalPaginas = totalPaginas;
        PaginasSemTexto = paginasSemTexto;
        Erro = null;
        ProcessadoEm = agora;
        // Texto novo: os trechos antigos, se existirem, precisam ser refeitos.
        ModeloDosVetores = null;
        IndexadoEm = null;
        ErroDaIndexacao = null;
    }

    public void IniciarIndexacao(string modelo)
    {
        ModeloDosVetores = modelo;
        IndexadoEm = null;
        ErroDaIndexacao = null;
    }

    public void FalharIndexacao(string erro)
    {
        ErroDaIndexacao = erro.Length > TamanhoMaximoErro ? erro[..TamanhoMaximoErro] : erro;
    }

    public void Falhar(string erro, DateTimeOffset agora)
    {
        Situacao = SituacaoLivro.Falhou;
        Erro = erro.Length > TamanhoMaximoErro ? erro[..TamanhoMaximoErro] : erro;
        ProcessadoEm = agora;
    }

    private static string? Vazio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    /// <summary>Tira qualquer pasta do nome enviado e limita o tamanho.</summary>
    private static string NomeDeExibicao(string nome)
    {
        var semPasta = Path.GetFileName(nome.Replace('\\', '/')).Trim();
        if (semPasta.Length == 0)
        {
            semPasta = "livro.pdf";
        }

        return semPasta.Length > TamanhoMaximoNomeArquivo ? semPasta[..TamanhoMaximoNomeArquivo] : semPasta;
    }
}
