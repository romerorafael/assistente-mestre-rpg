namespace AssistenteMestre.Api.Features.Campanhas;

/// <summary>
/// Campanha de um mestre: os livros que ela consulta e o texto que o mestre mantém
/// (ambientação, história troncal e anotações). Nesta fatia o texto só é guardado; a IA
/// passa a lê-lo na preparação (fatia 5), sem nunca alterá-lo (ADR 0012).
/// </summary>
public sealed class Campanha
{
    public const int TamanhoMaximoNome = 200;
    public const int TamanhoMaximoSistema = 100;
    public const int TamanhoMaximoEdicao = 50;
    public const int TamanhoMaximoAmbientacao = 10_000;
    public const int TamanhoMaximoHistoriaTroncal = 20_000;
    public const int TamanhoMaximoAnotacoes = 50_000;

    public Guid Id { get; private set; }
    public Guid MestreId { get; private set; }
    public string Nome { get; private set; }
    public string? Sistema { get; private set; }
    public string? Edicao { get; private set; }
    public string? Ambientacao { get; private set; }
    public string? HistoriaTroncal { get; private set; }
    public string? Anotacoes { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }
    public DateTimeOffset AtualizadaEm { get; private set; }

    /// <summary>
    /// Coluna de sistema <c>xmin</c> do PostgreSQL, que muda a cada UPDATE da linha. Serve de
    /// controle otimista: quem salva com uma versão antiga recebe 409 em vez de apagar sem
    /// saber o texto salvo por outra aba.
    /// </summary>
    public uint Versao { get; private set; }

    // Usado pelo EF Core ao ler do banco.
    private Campanha()
    {
        Nome = string.Empty;
    }

    public static Campanha Criar(Guid mestreId, DadosDaCampanha dados, DateTimeOffset agora)
    {
        var campanha = new Campanha
        {
            Id = Guid.CreateVersion7(agora),
            MestreId = mestreId,
            CriadaEm = agora,
        };
        campanha.Alterar(dados, agora);
        return campanha;
    }

    public void Alterar(DadosDaCampanha dados, DateTimeOffset agora)
    {
        Nome = dados.Nome.Trim();
        Sistema = Limpar(dados.Sistema);
        Edicao = Limpar(dados.Edicao);
        Ambientacao = Limpar(dados.Ambientacao);
        HistoriaTroncal = Limpar(dados.HistoriaTroncal);
        Anotacoes = Limpar(dados.Anotacoes);
        AtualizadaEm = agora;
    }

    /// <summary>
    /// Acrescenta um parágrafo ao fim da ambientação ou da história troncal (proposta aprovada,
    /// ADR 0015). Devolve falso, sem mudar nada, se o resultado passar do limite do campo.
    /// </summary>
    public bool Acrescentar(bool naHistoriaTroncal, string texto, DateTimeOffset agora)
    {
        var atual = naHistoriaTroncal ? HistoriaTroncal : Ambientacao;
        var novo = string.IsNullOrEmpty(atual) ? texto.Trim() : $"{atual}\n\n{texto.Trim()}";
        if (novo.Length > (naHistoriaTroncal ? TamanhoMaximoHistoriaTroncal : TamanhoMaximoAmbientacao))
        {
            return false;
        }

        if (naHistoriaTroncal)
        {
            HistoriaTroncal = novo;
        }
        else
        {
            Ambientacao = novo;
        }

        AtualizadaEm = agora;
        return true;
    }

    /// <summary>Texto só com espaços vira vazio: o banco não guarda "nada" de dois jeitos.</summary>
    private static string? Limpar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

/// <summary>Vínculo entre a campanha e um livro que ela consulta (regra 2 do domínio).</summary>
public sealed class LivroDaCampanha
{
    public Guid CampanhaId { get; private set; }
    public Guid LivroId { get; private set; }

    private LivroDaCampanha()
    {
    }

    public LivroDaCampanha(Guid campanhaId, Guid livroId)
    {
        CampanhaId = campanhaId;
        LivroId = livroId;
    }
}
