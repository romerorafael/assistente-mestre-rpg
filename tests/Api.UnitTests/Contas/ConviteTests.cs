using AssistenteMestre.Api.Features.Contas;

namespace AssistenteMestre.Api.UnitTests.Contas;

public sealed class ConviteTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 4, 20, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan SeteDias = TimeSpan.FromDays(7);

    [Fact]
    public void CriarNormalizaOEmail()
    {
        var (convite, _) = Convite.Criar("  Mestre@Exemplo.COM ", SeteDias, Agora);

        Assert.Equal("mestre@exemplo.com", convite.Email);
    }

    [Fact]
    public void CriarDefineValidadeAPartirDoMomentoInformado()
    {
        var (convite, _) = Convite.Criar("mestre@exemplo.com", SeteDias, Agora);

        Assert.Equal(Agora, convite.CriadoEm);
        Assert.Equal(Agora + SeteDias, convite.ExpiraEm);
        Assert.Null(convite.UsadoEm);
    }

    [Fact]
    public void CriarGuardaApenasOHashDoToken()
    {
        var (convite, token) = Convite.Criar("mestre@exemplo.com", SeteDias, Agora);

        Assert.NotEqual(token, convite.TokenHash);
        Assert.Equal(Convite.CalcularHash(token), convite.TokenHash);
        Assert.Equal(64, convite.TokenHash.Length); // SHA-256 em hexadecimal
    }

    [Fact]
    public void CadaConviteTemUmTokenDiferente()
    {
        var (_, primeiro) = Convite.Criar("mestre@exemplo.com", SeteDias, Agora);
        var (_, segundo) = Convite.Criar("mestre@exemplo.com", SeteDias, Agora);

        Assert.NotEqual(primeiro, segundo);
    }

    [Fact]
    public void TokenPodeIrNumLinkSemEscape()
    {
        var (_, token) = Convite.Criar("mestre@exemplo.com", SeteDias, Agora);

        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
    }

    [Theory]
    [InlineData("")]
    [InlineData("sem-arroba")]
    [InlineData("Nome <mestre@exemplo.com>")]
    public void CriarRecusaEmailInvalido(string email)
    {
        Assert.Throws<ArgumentException>(() => Convite.Criar(email, SeteDias, Agora));
    }

    [Fact]
    public void CriarRecusaEmailLongoDemais()
    {
        // Formato válido, só o tamanho passa do limite.
        var email = "a@" + string.Join('.', Enumerable.Repeat("exemplo123", 24)) + ".com";
        Assert.True(email.Length > Convite.TamanhoMaximoEmail);

        Assert.Throws<ArgumentException>(() => Convite.Criar(email, SeteDias, Agora));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CriarRecusaValidadeQueNaoSejaPositiva(int dias)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Convite.Criar("mestre@exemplo.com", TimeSpan.FromDays(dias), Agora));
    }

    [Fact]
    public void ConviteNovoPodeSerUsadoPeloEmailConvidado()
    {
        var (convite, _) = Convite.Criar("mestre@exemplo.com", SeteDias, Agora);

        Assert.True(convite.PodeSerUsadoPor(" MESTRE@exemplo.com", Agora.AddDays(1)));
    }

    [Fact]
    public void ConviteNaoPodeSerUsadoPorOutroEmail()
    {
        var (convite, _) = Convite.Criar("mestre@exemplo.com", SeteDias, Agora);

        Assert.False(convite.PodeSerUsadoPor("outro@exemplo.com", Agora));
    }

    [Fact]
    public void ConviteExpiraExatamenteNoFimDaValidade()
    {
        var (convite, _) = Convite.Criar("mestre@exemplo.com", SeteDias, Agora);

        Assert.True(convite.PodeSerUsadoPor("mestre@exemplo.com", convite.ExpiraEm.AddTicks(-1)));
        Assert.False(convite.PodeSerUsadoPor("mestre@exemplo.com", convite.ExpiraEm));
    }
}
