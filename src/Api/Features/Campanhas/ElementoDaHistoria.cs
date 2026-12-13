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

    /// <summary>Menor que a do personagem (50 mil): a lista traz até 200 elementos (decisão 7 da fatia 7).</summary>
    public const int TamanhoMaximoFicha = 10_000;

    public Guid Id { get; private set; }
    public Guid CampanhaId { get; private set; }
    public TipoDeElemento Tipo { get; private set; }
    public string Nome { get; private set; }
    public string? Descricao { get; private set; }
    public SituacaoDoElemento Situacao { get; private set; }

    /// <summary>
    /// Atributos do PNJ ou da criatura em texto livre, porque cada RPG tem os seus. Só o mestre
    /// escreve: a IA não lê nem altera a ficha (decisão 8 da fatia 7).
    /// </summary>
    public string? Ficha { get; private set; }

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

    /// <summary>Só PNJ e criatura têm ficha (decisão 7 da fatia 7).</summary>
    public static bool TipoTemFicha(TipoDeElemento tipo) => tipo is TipoDeElemento.Pnj or TipoDeElemento.Criatura;

    /// <param name="ficha">O tipo já foi conferido com <see cref="TipoTemFicha"/>.</param>
    public void DefinirFicha(string? ficha, DateTimeOffset agora)
    {
        Ficha = string.IsNullOrWhiteSpace(ficha) ? null : ficha.Trim();
        AtualizadoEm = agora;
    }

    /// <summary>Encerramento (ADR 0017): o que foi jogado deixa de ser planejado.</summary>
    public void MarcarComoOcorrido(DateTimeOffset agora)
    {
        Situacao = SituacaoDoElemento.Ocorrido;
        AtualizadoEm = agora;
    }

    /// <summary>
    /// Acrescenta um parágrafo ao fim da descrição, sem mexer no que o mestre escreveu (ADR 0017).
    /// Falso, sem mudar nada, se passar do limite.
    /// </summary>
    public bool AcrescentarNaDescricao(string texto, DateTimeOffset agora)
    {
        var novo = string.IsNullOrEmpty(Descricao) ? texto.Trim() : $"{Descricao}\n\n{texto.Trim()}";
        if (novo.Length > TamanhoMaximoDescricao)
        {
            return false;
        }

        Descricao = novo;
        AtualizadoEm = agora;
        return true;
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
