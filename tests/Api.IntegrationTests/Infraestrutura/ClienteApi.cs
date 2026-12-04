using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Contas;
using AssistenteMestre.Api.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests.Infraestrutura;

/// <summary>
/// Um "navegador" de teste: cada instância tem seus próprios cookies (sessão e CSRF).
/// </summary>
public sealed class ClienteApi(HttpClient http, CookieContainer cookies, Uri endereco) : IDisposable
{
    public HttpClient Http { get; } = http;

    public Cookie? Cookie(string nome) => cookies.GetCookies(endereco)[nome];

    /// <summary>Busca o token CSRF, como o Angular faz ao iniciar e depois de entrar ou sair.</summary>
    public async Task PrepararCsrfAsync()
    {
        using var resposta = await Http.GetAsync(new Uri("/api/csrf", UriKind.Relative));
        resposta.EnsureSuccessStatusCode();
    }

    public async Task<HttpResponseMessage> CadastrarAsync(string email, string senha, string convite)
    {
        await PrepararCsrfAsync();
        return await Http.PostAsJsonAsync("/api/contas/cadastro", new CadastroRequisicao(email, senha, convite));
    }

    public async Task<HttpResponseMessage> EntrarAsync(string email, string senha)
    {
        await PrepararCsrfAsync();
        return await Http.PostAsJsonAsync("/api/contas/login", new LoginRequisicao(email, senha));
    }

    public async Task<HttpResponseMessage> SairAsync()
    {
        await PrepararCsrfAsync();
        return await Http.PostAsync(new Uri("/api/contas/logout", UriKind.Relative), content: null);
    }

    public Task<HttpResponseMessage> ObterUsuarioAtualAsync() =>
        Http.GetAsync(new Uri("/api/contas/eu", UriKind.Relative));

    public void Dispose() => Http.Dispose();
}
