namespace AssistenteMestre.Api.Features.Preparacao;

/// <summary>
/// Conversa de preparação de uma campanha (operação 4 do discovery). É longa e guardada:
/// o mestre volta a ela depois. Nada dela altera a campanha; isso só acontece por proposta
/// aprovada (ADR 0012).
/// </summary>
public sealed class Conversa
{
    public const int TamanhoMaximoTitulo = 100;

    public Guid Id { get; private set; }
    public Guid CampanhaId { get; private set; }

    /// <summary>Preparação ou Mesa (decisão 4 da fatia 6). As rotas de cada modo só veem as suas.</summary>
    public ModoDaConversa Modo { get; private set; }

    /// <summary>Só na Mesa: a sessão da conversa, uma por sessão.</summary>
    public Guid? SessaoId { get; private set; }

    public string Titulo { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }
    public DateTimeOffset AtualizadaEm { get; private set; }

    private Conversa()
    {
        Titulo = string.Empty;
    }

    public static Conversa Criar(Guid campanhaId, string titulo, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(agora),
        CampanhaId = campanhaId,
        Modo = ModoDaConversa.Preparacao,
        Titulo = titulo.Trim(),
        CriadaEm = agora,
        AtualizadaEm = agora,
    };

    /// <param name="sessaoId">Já conferida como sessão da mesma campanha.</param>
    public static Conversa DaMesa(Guid campanhaId, Guid sessaoId, string titulo, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(agora),
        CampanhaId = campanhaId,
        Modo = ModoDaConversa.Mesa,
        SessaoId = sessaoId,
        Titulo = titulo.Trim(),
        CriadaEm = agora,
        AtualizadaEm = agora,
    };

    public void Renomear(string titulo) => Titulo = titulo.Trim();

    public void Movimentar(DateTimeOffset agora) => AtualizadaEm = agora;
}

public enum ModoDaConversa
{
    Preparacao,
    Mesa,
}

public enum PapelNaConversa
{
    Mestre,
    Assistente,
}

public enum SituacaoDaMensagem
{
    Completa,

    /// <summary>O mestre parou ou saiu da tela no meio da resposta: o texto é parcial.</summary>
    Interrompida,

    /// <summary>A IA caiu no meio: o texto é parcial.</summary>
    Falhou,
}

public sealed class MensagemDaConversa
{
    /// <summary>Limite do que o mestre escreve. A resposta da IA é limitada pelos tokens.</summary>
    public const int TamanhoMaximoDoMestre = 2_000;

    public const int TamanhoMaximoTexto = 20_000;

    public Guid Id { get; private set; }
    public Guid ConversaId { get; private set; }
    public PapelNaConversa Papel { get; private set; }
    public string Texto { get; private set; }
    public SituacaoDaMensagem Situacao { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }

    /// <summary>Só na Mesa: as opções da IA, em JSON (ADR 0016). O texto guarda as mesmas opções legíveis.</summary>
    public string? Opcoes { get; private set; }

    /// <summary>Só na Mesa: a mensagem de opções de onde saiu este detalhe.</summary>
    public Guid? DetalheDe { get; private set; }

    /// <summary>Só na Mesa: a posição (a partir de 0) da opção detalhada.</summary>
    public int? OpcaoDetalhada { get; private set; }

    private MensagemDaConversa()
    {
        Texto = string.Empty;
    }

    public static MensagemDaConversa DoMestre(Guid conversaId, string texto, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(agora),
        ConversaId = conversaId,
        Papel = PapelNaConversa.Mestre,
        Texto = texto.Trim(),
        Situacao = SituacaoDaMensagem.Completa,
        CriadaEm = agora,
    };

    public static MensagemDaConversa DoAssistente(
        Guid conversaId, string texto, SituacaoDaMensagem situacao, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(agora),
        ConversaId = conversaId,
        Papel = PapelNaConversa.Assistente,
        Texto = texto.Length > TamanhoMaximoTexto ? texto[..TamanhoMaximoTexto] : texto,
        Situacao = situacao,
        CriadaEm = agora,
    };

    internal void DefinirOpcoes(string opcoesJson) => Opcoes = opcoesJson;

    internal void DefinirDetalhe(Guid opcoesId, int indice)
    {
        DetalheDe = opcoesId;
        OpcaoDetalhada = indice;
    }
}

public static class MensagensDaMesa
{
    /// <summary>Opções da IA na Mesa: o texto legível vai para o histórico, o JSON para a tela.</summary>
    public static MensagemDaConversa Opcoes(Guid conversaId, string texto, string opcoesJson, DateTimeOffset agora)
    {
        var mensagem = MensagemDaConversa.DoAssistente(conversaId, texto, SituacaoDaMensagem.Completa, agora);
        mensagem.DefinirOpcoes(opcoesJson);
        return mensagem;
    }

    /// <summary>Detalhe de uma opção, completo, interrompido ou com falha.</summary>
    public static MensagemDaConversa Detalhe(
        Guid conversaId, Guid opcoesId, int indice, string texto, SituacaoDaMensagem situacao, DateTimeOffset agora)
    {
        var mensagem = MensagemDaConversa.DoAssistente(conversaId, texto, situacao, agora);
        mensagem.DefinirDetalhe(opcoesId, indice);
        return mensagem;
    }
}

/// <summary>
/// Trecho enviado à IA junto com uma mensagem, pelo número que ela viu. Título e página são
/// copiados: se o livro for excluído, a citação continua, sem o texto do livro (regra 12).
/// O texto não é copiado; vem do trecho enquanto o livro existir.
/// </summary>
public sealed class FonteDaMensagem
{
    public Guid MensagemId { get; private set; }
    public int Numero { get; private set; }

    /// <summary>Nulo quando o livro foi excluído.</summary>
    public Guid? LivroId { get; private set; }

    public string Livro { get; private set; }
    public int Pagina { get; private set; }
    public string? PaginaImpressa { get; private set; }
    public int Ordem { get; private set; }
    public bool Citada { get; private set; }

    private FonteDaMensagem()
    {
        Livro = string.Empty;
    }

    public FonteDaMensagem(
        Guid mensagemId, int numero, Guid livroId, string livro, int pagina, string? paginaImpressa, int ordem, bool citada)
    {
        MensagemId = mensagemId;
        Numero = numero;
        LivroId = livroId;
        Livro = livro;
        Pagina = pagina;
        PaginaImpressa = paginaImpressa;
        Ordem = ordem;
        Citada = citada;
    }
}
