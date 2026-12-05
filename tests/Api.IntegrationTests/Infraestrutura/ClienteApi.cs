using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Features.Contas;
using AssistenteMestre.Api.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests.Infraestrutura;

/// <summary>
/// Um "navegador" de teste: cada instância tem seus próprios cookies (sessão e CSRF).
/// </summary>
public sealed class ClienteApi(HttpClient http, CookieContainer cookies, Uri endereco) : IDisposable
{
    /// <summary>Os cookies desta "aba", para montar um cliente com a mesma sessão.</summary>
    public CookieContainer Cookies { get; } = cookies;

    /// <summary>Como a API: enums em texto.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public HttpClient Http { get; } = http;

    public Cookie? Cookie(string nome) => Cookies.GetCookies(endereco)[nome];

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

    /// <summary>Envia um PDF como o formulário do Angular (multipart/form-data).</summary>
    public async Task<HttpResponseMessage> EnviarLivroAsync(
        byte[] arquivo, string titulo = "Livro de teste", string nomeArquivo = "teste.pdf", string idioma = "pt-BR")
    {
        using var formulario = new MultipartFormDataContent();
        var conteudo = new ByteArrayContent(arquivo);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        formulario.Add(conteudo, "arquivo", nomeArquivo);
        formulario.Add(new StringContent(titulo), "titulo");
        formulario.Add(new StringContent(idioma), "idioma");
        formulario.Add(new StringContent("Sistema aberto"), "sistema");
        return await Http.PostAsync(new Uri("/api/livros", UriKind.Relative), formulario);
    }

    /// <summary>Envia e devolve o livro criado; falha o teste se o envio for recusado.</summary>
    public async Task<LivroResposta> EnviarLivroComSucessoAsync(byte[] arquivo)
    {
        using var resposta = await EnviarLivroAsync(arquivo);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<LivroResposta>(Json))!;
    }

    public async Task<LivroDetalheResposta?> ObterLivroAsync(Guid id)
    {
        using var resposta = await Http.GetAsync(new Uri($"/api/livros/{id}", UriKind.Relative));
        return resposta.StatusCode == HttpStatusCode.NotFound
            ? null
            : await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<LivroDetalheResposta>(Json);
    }

    /// <summary>Espera o processador em segundo plano terminar (sem sleep fixo longo).</summary>
    public async Task<LivroDetalheResposta> EsperarProcessamentoAsync(Guid id)
    {
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < limite)
        {
            var detalhe = await ObterLivroAsync(id) ?? throw new InvalidOperationException("Livro sumiu.");
            if (detalhe.Livro.Situacao is SituacaoLivro.Concluido or SituacaoLivro.Falhou)
            {
                return detalhe;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("O livro não foi processado em 30 s.");
    }

    public void Dispose() => Http.Dispose();
}
