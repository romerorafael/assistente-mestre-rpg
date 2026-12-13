using AssistenteMestre.Api.Features.Campanhas;

namespace AssistenteMestre.Api.Features.Preparacao;

/// <summary>
/// Os três primeiros vêm da preparação, onde a IA só cria e acrescenta (ADR 0015). Os outros
/// três só vêm do encerramento, a partir do resumo do que foi jogado (ADR 0017): ainda sem apagar
/// nem reescrever nada.
/// </summary>
public enum TipoDeProposta
{
    NovoElemento,
    AcrescimoNaAmbientacao,
    AcrescimoNaHistoriaTroncal,
    NovoElementoOcorrido,
    MarcarComoOcorrido,
    AcrescimoNoElemento,
}

public enum SituacaoDaProposta
{
    Pendente,
    Aprovada,
    Recusada,
}

/// <summary>
/// Mudança sugerida pela IA, que só vale depois da aprovação do mestre (regra 4, ADR 0012).
/// A aprovada guarda o texto final, já com as edições do mestre; a recusada fica registrada.
/// </summary>
public sealed class Proposta
{
    public const int TamanhoMaximoNome = ElementoDaHistoria.TamanhoMaximoNome;
    public const int TamanhoMaximoTexto = 2_000;

    public Guid Id { get; private set; }
    public Guid CampanhaId { get; private set; }

    /// <summary>Conversa de origem, na preparação. Fica nula quando a conversa é excluída: a proposta continua valendo.</summary>
    public Guid? ConversaId { get; private set; }

    /// <summary>Sessão de origem, no encerramento (ADR 0017). Também fica nula quando a sessão é excluída.</summary>
    public Guid? SessaoId { get; private set; }

    public TipoDeProposta Tipo { get; private set; }

    /// <summary>Só nos tipos que criam elemento.</summary>
    public TipoDeElemento? TipoDoElemento { get; private set; }

    public string? Nome { get; private set; }
    public string Texto { get; private set; }
    public SituacaoDaProposta Situacao { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }
    public DateTimeOffset? DecididaEm { get; private set; }

    /// <summary>
    /// Elemento criado ao aprovar, ou o elemento que a proposta marca ou completa (desde a
    /// criação). Fica nulo se o elemento for excluído.
    /// </summary>
    public Guid? ElementoId { get; private set; }

    public bool CriaElemento => Tipo is TipoDeProposta.NovoElemento or TipoDeProposta.NovoElementoOcorrido;

    public bool AlteraElemento => Tipo is TipoDeProposta.MarcarComoOcorrido or TipoDeProposta.AcrescimoNoElemento;

    /// <summary>xmin: duas abas não aprovam a mesma proposta duas vezes.</summary>
    public uint Versao { get; private set; }

    private Proposta()
    {
        Texto = string.Empty;
    }

    public static Proposta Criar(
        Guid campanhaId, Guid conversaId, TipoDeProposta tipo, TipoDeElemento? tipoDoElemento, string? nome, string texto, DateTimeOffset agora) =>
        new()
        {
            Id = Guid.CreateVersion7(agora),
            CampanhaId = campanhaId,
            ConversaId = conversaId,
            Tipo = tipo,
            TipoDoElemento = tipo == TipoDeProposta.NovoElemento ? tipoDoElemento : null,
            Nome = tipo == TipoDeProposta.NovoElemento ? nome?.Trim() : null,
            Texto = texto.Trim(),
            Situacao = SituacaoDaProposta.Pendente,
            CriadaEm = agora,
        };

    /// <param name="elementoId">O elemento existente que a proposta marca ou completa, já conferido.</param>
    public static Proposta CriarDoEncerramento(
        Guid campanhaId,
        Guid sessaoId,
        TipoDeProposta tipo,
        TipoDeElemento? tipoDoElemento,
        string? nome,
        string texto,
        Guid? elementoId,
        DateTimeOffset agora)
    {
        var proposta = new Proposta
        {
            Id = Guid.CreateVersion7(agora),
            CampanhaId = campanhaId,
            SessaoId = sessaoId,
            Tipo = tipo,
            Texto = texto.Trim(),
            Situacao = SituacaoDaProposta.Pendente,
            CriadaEm = agora,
        };
        if (proposta.CriaElemento)
        {
            proposta.TipoDoElemento = tipoDoElemento;
            proposta.Nome = nome?.Trim();
        }

        if (proposta.AlteraElemento)
        {
            proposta.ElementoId = elementoId;
        }

        return proposta;
    }

    public void Aprovar(TipoDeElemento? tipoDoElemento, string? nome, string texto, Guid? elementoId, DateTimeOffset agora)
    {
        if (CriaElemento)
        {
            TipoDoElemento = tipoDoElemento;
            Nome = nome?.Trim();
        }

        Texto = texto.Trim();
        ElementoId = elementoId;
        Situacao = SituacaoDaProposta.Aprovada;
        DecididaEm = agora;
    }

    public void Recusar(DateTimeOffset agora)
    {
        Situacao = SituacaoDaProposta.Recusada;
        DecididaEm = agora;
    }
}
