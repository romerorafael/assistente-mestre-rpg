using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;

namespace AssistenteMestre.Api.Features.Contas;

/// <summary>
/// Convite de cadastro (ADR 0007). O token só existe no link entregue ao convidado;
/// o banco guarda o hash, como se faz com senhas.
/// </summary>
public sealed class Convite
{
    public const int TamanhoMaximoEmail = 256;

    public Guid Id { get; private set; }
    public string Email { get; private set; }
    public string TokenHash { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset ExpiraEm { get; private set; }
    public DateTimeOffset? UsadoEm { get; private set; }

    // Usado pelo EF Core ao ler do banco.
    private Convite()
    {
        Email = string.Empty;
        TokenHash = string.Empty;
    }

    private Convite(string email, string tokenHash, DateTimeOffset criadoEm, DateTimeOffset expiraEm)
    {
        Id = Guid.CreateVersion7(criadoEm);
        Email = email;
        TokenHash = tokenHash;
        CriadoEm = criadoEm;
        ExpiraEm = expiraEm;
    }

    /// <summary>
    /// Cria um convite e devolve o token em texto, que deve ir só para o link.
    /// </summary>
    public static (Convite Convite, string Token) Criar(string email, TimeSpan validade, DateTimeOffset agora)
    {
        var emailNormalizado = NormalizarEmail(email);
        if (!EmailValido(emailNormalizado))
        {
            throw new ArgumentException("E-mail inválido.", nameof(email));
        }

        if (validade <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(validade), "A validade precisa ser positiva.");
        }

        // 32 bytes aleatórios (256 bits): impossível de adivinhar, então um hash simples basta.
        var token = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var convite = new Convite(emailNormalizado, CalcularHash(token), agora, agora + validade);
        return (convite, token);
    }

    /// <summary>
    /// O convite vale uma vez, até expirar, e só para o e-mail convidado.
    /// </summary>
    public bool PodeSerUsadoPor(string email, DateTimeOffset agora) =>
        UsadoEm is null
        && agora < ExpiraEm
        && string.Equals(NormalizarEmail(email), Email, StringComparison.Ordinal);

    public static string CalcularHash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();

    private static bool EmailValido(string email) =>
        email.Length <= TamanhoMaximoEmail
        && MailAddress.TryCreate(email, out var endereco)
        && endereco.Address == email;

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
