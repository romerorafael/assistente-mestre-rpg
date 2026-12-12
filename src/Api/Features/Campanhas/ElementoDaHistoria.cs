namespace AssistenteMestre.Api.Features.Campanhas;

/// <summary>
/// Tipos genéricos de RPG (decisão 2 da fatia 5). Nenhum é de um sistema específico: o
/// nome próprio de cada coisa (um santuário, um clã) fica no nome e na descrição.
/// </summary>
public enum TipoDeElemento
{
    Pnj,
    Criatura,
    Local,
    Faccao,
    Trama,
    Outro,
}

/// <summary>Regra 8 do domínio: o planejado não é fato até ser jogado.</summary>
public enum SituacaoDoElemento
{
    Planejado,
    Ocorrido,
}

/// <summary>
/// Elemento da história de uma campanha: PNJ, criatura, local, facção, trama etc. É o
/// destino das propostas da IA (ADR 0012), mas o mestre também cria e edita à mão.
/// </summary>
public sealed class ElementoDaHistoria
{
    public const int TamanhoMaximoNome = 200;
    public const int TamanhoMaximoDescricao = 5_000;

    public Guid Id { get; private set; }
    public Guid CampanhaId { get; private set; }
    public TipoDeElemento Tipo { get; private set; }
    public string Nome { get; private set; }
    public string? Descricao { get; private set; }
    public SituacaoDoElemento Situacao { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }

    /// <summary>Coluna de sistema xmin: controle otimista, como na campanha e no personagem.</summary>
    public uint Versao { get; private set; }

    private ElementoDaHistoria()
    {
        Nome = string.Empty;
    }

    public static ElementoDaHistoria Criar(Guid campanhaId, DadosDoElemento dados, DateTimeOffset agora)
    {
        var elemento = new ElementoDaHistoria
        {
            Id = Guid.CreateVersion7(agora),
            CampanhaId = campanhaId,
            CriadoEm = agora,
        };
        elemento.Alterar(dados, agora);
        return elemento;
    }

    public void Alterar(DadosDoElemento dados, DateTimeOffset agora)
    {
        Tipo = dados.Tipo;
        Nome = dados.Nome.Trim();
        Descricao = string.IsNullOrWhiteSpace(dados.Descricao) ? null : dados.Descricao.Trim();
        Situacao = dados.Situacao;
        AtualizadoEm = agora;
    }
}
