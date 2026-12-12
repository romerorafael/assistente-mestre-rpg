namespace AssistenteMestre.Api.Features.Sessoes;

/// <summary>
/// Um dia de jogo de uma campanha (decisão 2 da fatia 6): data, personagens presentes e o
/// plano da noite em texto livre. É o que a Mesa lê para adaptar a história (casos c e d do
/// discovery). O resumo, escrito só pelo mestre, é o encerramento (fatia 7): a sessão com
/// resumo está encerrada, sem coluna própria (decisão 2 da fatia 7).
/// </summary>
public sealed class Sessao
{
    public const int TamanhoMaximoPlano = 1_500;
    public const int TamanhoMaximoResumo = 4_000;

    public Guid Id { get; private set; }
    public Guid CampanhaId { get; private set; }
    public DateOnly Data { get; private set; }
    public string? Plano { get; private set; }

    /// <summary>O que foi jogado, nas palavras do mestre (decisão 1 da fatia 7). A IA não escreve aqui.</summary>
    public string? Resumo { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }
    public DateTimeOffset AtualizadaEm { get; private set; }

    /// <summary>Coluna de sistema xmin: controle otimista, como na campanha e nos elementos.</summary>
    public uint Versao { get; private set; }

    private Sessao()
    {
    }

    public static Sessao Criar(Guid campanhaId, DateOnly data, string? plano, DateTimeOffset agora)
    {
        var sessao = new Sessao
        {
            Id = Guid.CreateVersion7(agora),
            CampanhaId = campanhaId,
            CriadaEm = agora,
        };
        sessao.Alterar(data, plano, agora);
        return sessao;
    }

    public void Alterar(DateOnly data, string? plano, DateTimeOffset agora)
    {
        Data = data;
        Plano = string.IsNullOrWhiteSpace(plano) ? null : plano.Trim();
        AtualizadaEm = agora;
    }

    /// <summary>Apagar o resumo reabre a sessão.</summary>
    public void DefinirResumo(string? resumo, DateTimeOffset agora)
    {
        Resumo = string.IsNullOrWhiteSpace(resumo) ? null : resumo.Trim();
        AtualizadaEm = agora;
    }
}

/// <summary>
/// Personagem presente numa sessão (decisão 3): a presença é por personagem, porque é sobre
/// personagens que a IA raciocina. Quem não está na lista está ausente.
/// </summary>
public sealed class PresencaNaSessao
{
    public Guid SessaoId { get; private set; }
    public Guid PersonagemId { get; private set; }

    private PresencaNaSessao()
    {
    }

    /// <param name="personagemId">Já conferido como personagem da mesma campanha.</param>
    public PresencaNaSessao(Guid sessaoId, Guid personagemId)
    {
        SessaoId = sessaoId;
        PersonagemId = personagemId;
    }
}
