namespace AssistenteMestre.Api.Features.Campanhas;

/// <summary>
/// Jogador de uma campanha. Existe só como registro (discovery: sem acesso de jogadores) e
/// guarda o mínimo de dados de uma pessoa real: o nome ou apelido.
/// </summary>
public sealed class Jogador
{
    public const int TamanhoMaximoNome = 100;

    public Guid Id { get; private set; }
    public Guid CampanhaId { get; private set; }
    public string Nome { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }

    private Jogador()
    {
        Nome = string.Empty;
    }

    public static Jogador Criar(Guid campanhaId, string nome, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(agora),
        CampanhaId = campanhaId,
        Nome = nome.Trim(),
        CriadoEm = agora,
    };

    public void Renomear(string nome) => Nome = nome.Trim();
}

/// <summary>
/// Personagem de um jogador. Os campos são genéricos de propósito: atributos estruturados
/// seriam de um sistema específico. A ficha atual é texto livre, o mesmo formato que a
/// leitura de DOCX/PDF da fatia 8 vai produzir. Só a ficha atual é mantida (regra 11).
/// </summary>
public sealed class Personagem
{
    public const int TamanhoMaximoNome = 200;
    public const int TamanhoMaximoFicha = 50_000;
    public const int TamanhoMaximoHistoria = 20_000;

    public Guid Id { get; private set; }
    public Guid CampanhaId { get; private set; }
    public Guid JogadorId { get; private set; }
    public string Nome { get; private set; }
    public string? Ficha { get; private set; }
    public string? Historia { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }

    /// <summary>Coluna de sistema xmin: controle otimista, como na campanha.</summary>
    public uint Versao { get; private set; }

    private Personagem()
    {
        Nome = string.Empty;
    }

    /// <param name="jogadorId">Já conferido como jogador da mesma campanha.</param>
    public static Personagem Criar(Guid campanhaId, Guid jogadorId, DadosDoPersonagem dados, DateTimeOffset agora)
    {
        var personagem = new Personagem
        {
            Id = Guid.CreateVersion7(agora),
            CampanhaId = campanhaId,
            CriadoEm = agora,
        };
        personagem.Alterar(jogadorId, dados, agora);
        return personagem;
    }

    public void Alterar(Guid jogadorId, DadosDoPersonagem dados, DateTimeOffset agora)
    {
        JogadorId = jogadorId;
        Nome = dados.Nome.Trim();
        Ficha = string.IsNullOrWhiteSpace(dados.Ficha) ? null : dados.Ficha.Trim();
        Historia = string.IsNullOrWhiteSpace(dados.Historia) ? null : dados.Historia.Trim();
        AtualizadoEm = agora;
    }
}
