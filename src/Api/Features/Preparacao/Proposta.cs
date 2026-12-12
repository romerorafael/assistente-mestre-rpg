using AssistenteMestre.Api.Features.Campanhas;

namespace AssistenteMestre.Api.Features.Preparacao;

/// <summary>Só criar e acrescentar: a IA não altera nem apaga o que existe (ADR 0015).</summary>
public enum TipoDeProposta
{
    NovoElemento,
    AcrescimoNaAmbientacao,
    AcrescimoNaHistoriaTroncal,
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

    /// <summary>Fica nula quando a conversa é excluída: a proposta continua valendo.</summary>
    public Guid? ConversaId { get; private set; }

    public TipoDeProposta Tipo { get; private set; }

    /// <summary>Só em novo elemento.</summary>
    public TipoDeElemento? TipoDoElemento { get; private set; }

    public string? Nome { get; private set; }
    public string Texto { get; private set; }
    public SituacaoDaProposta Situacao { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }
    public DateTimeOffset? DecididaEm { get; private set; }

    /// <summary>Elemento criado ao aprovar.</summary>
    public Guid? ElementoId { get; private set; }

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

    public void Aprovar(TipoDeElemento? tipoDoElemento, string? nome, string texto, Guid? elementoId, DateTimeOffset agora)
    {
        if (Tipo == TipoDeProposta.NovoElemento)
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
