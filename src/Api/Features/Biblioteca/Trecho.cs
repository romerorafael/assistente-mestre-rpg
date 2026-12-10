using NpgsqlTypes;
using Pgvector;

namespace AssistenteMestre.Api.Features.Biblioteca;

/// <summary>
/// Pedaço do texto de uma página, a unidade da busca (o "Trecho" do domínio). Nunca
/// atravessa páginas: assim a citação aponta sempre para a página exata (ADR 0013).
/// A chave (livro, página, ordem) também serve de desempate fixo na busca.
/// </summary>
public sealed class Trecho
{
    public Guid LivroId { get; private set; }

    /// <summary>Página do PDF (ADR 0014).</summary>
    public int Pagina { get; private set; }

    /// <summary>Posição do trecho dentro da página, começando em 1.</summary>
    public int Ordem { get; private set; }

    public string Texto { get; private set; }

    /// <summary>Configuração de texto do PostgreSQL usada na busca por palavras (por exemplo, portuguese).</summary>
    public string Dicionario { get; private set; }

    /// <summary>Palavras normalizadas para a busca textual; preenchidas pelo banco ao criar o trecho.</summary>
    public NpgsqlTsVector? Palavras { get; private set; }

    /// <summary>Vazio até a IA gerar o vetor: a indexação pode parar e continuar de onde estava.</summary>
    public Vector? Vetor { get; private set; }

    private Trecho()
    {
        Texto = string.Empty;
        Dicionario = string.Empty;
    }

    public Trecho(Guid livroId, int pagina, int ordem, string texto, string dicionario)
    {
        LivroId = livroId;
        Pagina = pagina;
        Ordem = ordem;
        Texto = texto;
        Dicionario = dicionario;
    }

    public void DefinirVetor(Vector vetor) => Vetor = vetor;
}
