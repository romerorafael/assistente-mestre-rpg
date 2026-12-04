using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Contas;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Mvc;

namespace AssistenteMestre.Api.IntegrationTests.Contas;

[Collection(ColecaoApi.Nome)]
public sealed class ContasTests(ApiFactory api)
{
    private const string Senha = "uma senha bem longa";

    [Fact]
    public async Task CadastroComConviteValidoPermiteEntrarEVerAConta()
    {
        var email = ApiFactory.EmailUnico();
        var convite = await api.CriarConviteAsync(email);
        using var cliente = api.CriarCliente();

        using var cadastro = await cliente.CadastrarAsync(email.ToUpperInvariant(), Senha, convite);
        using var login = await cliente.EntrarAsync(email, Senha);
        using var eu = await cliente.ObterUsuarioAtualAsync();

        Assert.Equal(HttpStatusCode.NoContent, cadastro.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, eu.StatusCode);
        var usuario = await eu.Content.ReadFromJsonAsync<UsuarioResposta>(TestContext.Current.CancellationToken);
        Assert.Equal(email, usuario!.Email);
    }

    [Fact]
    public async Task ConviteNaoPodeSerUsadoDuasVezes()
    {
        var email = ApiFactory.EmailUnico();
        var convite = await api.CriarConviteAsync(email);
        using var cliente = api.CriarCliente();

        using var primeiro = await cliente.CadastrarAsync(email, Senha, convite);
        using var segundo = await cliente.CadastrarAsync(email, Senha, convite);

        Assert.Equal(HttpStatusCode.NoContent, primeiro.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, segundo.StatusCode);
    }

    [Fact]
    public async Task CadastrosSimultaneosComOMesmoConviteCriamUmaSoConta()
    {
        var email = ApiFactory.EmailUnico();
        var convite = await api.CriarConviteAsync(email);
        var clientes = Enumerable.Range(0, 5).Select(_ => api.CriarCliente()).ToList();

        var respostas = await Task.WhenAll(clientes.Select(c => c.CadastrarAsync(email, Senha, convite)));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.All(respostas.Where(r => r.StatusCode != HttpStatusCode.NoContent),
            r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        foreach (var item in respostas.Cast<IDisposable>().Concat(clientes))
        {
            item.Dispose();
        }
    }

    [Fact]
    public async Task ConviteExpiradoEhRecusado()
    {
        var email = ApiFactory.EmailUnico();
        var convite = await api.CriarConviteAsync(email, criadoEm: DateTimeOffset.UtcNow.AddDays(-8), dias: 7);
        using var cliente = api.CriarCliente();

        using var resposta = await cliente.CadastrarAsync(email, Senha, convite);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task ConviteDeOutroEmailEhRecusado()
    {
        var convite = await api.CriarConviteAsync(ApiFactory.EmailUnico());
        using var cliente = api.CriarCliente();

        using var resposta = await cliente.CadastrarAsync(ApiFactory.EmailUnico(), Senha, convite);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task SenhaCurtaDevolveErroEMantemOConviteDisponivel()
    {
        var email = ApiFactory.EmailUnico();
        var convite = await api.CriarConviteAsync(email);
        using var cliente = api.CriarCliente();

        using var curta = await cliente.CadastrarAsync(email, "curta", convite);
        using var valida = await cliente.CadastrarAsync(email, Senha, convite);

        Assert.Equal(HttpStatusCode.BadRequest, curta.StatusCode);
        var problema = await curta.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Contains("Senha", problema!.Errors.Keys);
        // A transação desfez a marcação de uso: o convite ainda vale.
        Assert.Equal(HttpStatusCode.NoContent, valida.StatusCode);
    }

    [Fact]
    public async Task PostSemTokenCsrfEhRecusado()
    {
        using var cliente = api.CriarCliente();

        // Sem chamar /api/csrf antes: não há cookie nem cabeçalho.
        using var resposta = await cliente.Http.PostAsJsonAsync(
            "/api/contas/login", new LoginRequisicao(ApiFactory.EmailUnico(), Senha), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task TokenCsrfAnonimoNaoValeDepoisDoLogin()
    {
        var email = await CriarContaAsync();
        using var cliente = api.CriarCliente();
        using var login = await cliente.EntrarAsync(email, Senha);

        // Logout sem buscar token novo: o token em mãos foi emitido para "anônimo".
        using var resposta = await cliente.Http.PostAsync(new Uri("/api/contas/logout", UriKind.Relative), content: null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task UsuarioAtualSemLoginDevolve401()
    {
        using var cliente = api.CriarCliente();

        using var resposta = await cliente.ObterUsuarioAtualAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task LoginComSenhaErradaDevolve401()
    {
        var email = await CriarContaAsync();
        using var cliente = api.CriarCliente();

        using var resposta = await cliente.EntrarAsync(email, "senha errada demais");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task CincoSenhasErradasBloqueiamAContaMesmoComASenhaCerta()
    {
        var email = await CriarContaAsync();
        using var cliente = api.CriarCliente();

        var status = new List<HttpStatusCode>();
        for (var tentativa = 0; tentativa < 5; tentativa++)
        {
            using var errada = await cliente.EntrarAsync(email, "senha errada demais");
            status.Add(errada.StatusCode);
        }

        using var certa = await cliente.EntrarAsync(email, Senha);

        Assert.All(status.Take(4), s => Assert.Equal(HttpStatusCode.Unauthorized, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, status[4]);
        Assert.Equal(HttpStatusCode.TooManyRequests, certa.StatusCode);
    }

    [Fact]
    public async Task LogoutEncerraASessao()
    {
        var email = await CriarContaAsync();
        using var cliente = api.CriarCliente();
        using var login = await cliente.EntrarAsync(email, Senha);

        using var sair = await cliente.SairAsync();
        using var eu = await cliente.ObterUsuarioAtualAsync();

        Assert.Equal(HttpStatusCode.NoContent, sair.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, eu.StatusCode);
    }

    [Fact]
    public async Task CookieDeSessaoEhProtegido()
    {
        var email = await CriarContaAsync();
        using var cliente = api.CriarCliente();

        using var login = await cliente.EntrarAsync(email, Senha);

        var setCookie = login.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith(ContasServicos.NomeCookieSessao + "=", StringComparison.Ordinal))
            .ToUpperInvariant();
        Assert.Contains("HTTPONLY", setCookie, StringComparison.Ordinal);
        Assert.Contains("SECURE", setCookie, StringComparison.Ordinal);
        Assert.Contains("SAMESITE=STRICT", setCookie, StringComparison.Ordinal);
    }

    private async Task<string> CriarContaAsync()
    {
        var email = ApiFactory.EmailUnico();
        var convite = await api.CriarConviteAsync(email);
        using var cliente = api.CriarCliente();
        using var cadastro = await cliente.CadastrarAsync(email, Senha, convite);
        Assert.Equal(HttpStatusCode.NoContent, cadastro.StatusCode);
        return email;
    }
}
