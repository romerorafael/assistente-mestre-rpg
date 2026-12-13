using System.Net;
using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Features.Contas;
using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using AssistenteMestre.Api.Testes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace AssistenteMestre.Api.IntegrationTests.Infraestrutura;

/// <summary>
/// Sobe a API em memória contra um PostgreSQL descartável no Docker, com a mesma
/// imagem do compose.yaml. Um banco por execução, compartilhado entre os testes:
/// cada teste usa e-mails próprios para não interferir nos outros.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private static readonly Uri Endereco = new("https://localhost");

    private readonly PostgreSqlContainer _banco = new PostgreSqlBuilder("pgvector/pgvector:0.8.7-pg18").Build();

    /// <summary>wwwroot falso: os testes não dependem do build do Angular.</summary>
    private readonly DirectoryInfo _wwwroot = Directory.CreateTempSubdirectory("assistente-wwwroot-");

    /// <summary>PDFs enviados nos testes; apagada ao final.</summary>
    public DirectoryInfo PastaArquivos { get; } = Directory.CreateTempSubdirectory("assistente-arquivos-");

    /// <summary>IA falsa e determinística, compartilhada pelos testes da coleção (que rodam em sequência).</summary>
    public GeradorDeVetoresFalso Vetores { get; } = new();

    public ModeloDeLinguagemFalso Modelo { get; } = new();

    /// <summary>OCR falso (ADR 0018): lê o comentário dos JPEGs de <see cref="EscaneadoDeTeste"/>.</summary>
    public LeitorDeImagemFalso Ocr { get; } = new();

    /// <summary>Limite pequeno para testar o tamanho sem enviar 200 MB.</summary>
    public const long TamanhoMaximoBytes = 512 * 1024;

    public async ValueTask InitializeAsync()
    {
        await File.WriteAllTextAsync(Path.Combine(_wwwroot.FullName, "index.html"), "<!doctype html><p>index</p>");
        await File.WriteAllTextAsync(Path.Combine(_wwwroot.FullName, "main.js"), "console.log('main');");
        await _banco.StartAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _banco.DisposeAsync();
        _wwwroot.Delete(recursive: true);
        PastaArquivos.Delete(recursive: true);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testes");
        builder.UseWebRoot(_wwwroot.FullName);
        builder.ConfigureAppConfiguration((_, configuracao) => configuracao.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Banco"] = _banco.GetConnectionString(),
                ["Contas:TentativasPorMinuto"] = "1000",
                ["Biblioteca:PastaArquivos"] = PastaArquivos.FullName,
                ["Biblioteca:TamanhoMaximoBytes"] = TamanhoMaximoBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["Biblioteca:SegundosEntreVerificacoes"] = "1",
            }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IGeradorDeVetores>();
            services.AddSingleton<IGeradorDeVetores>(Vetores);
            services.RemoveAll<IModeloDeLinguagem>();
            services.AddSingleton<IModeloDeLinguagem>(Modelo);
            services.RemoveAll<ILeitorDeImagem>();
            services.AddSingleton<ILeitorDeImagem>(Ocr);
        });
    }

    /// <summary>Cliente que guarda cookies e envia o token CSRF como o Angular.</summary>
    public ClienteApi CriarCliente()
    {
        var cookies = new CookieContainer();
        var http = CreateDefaultClient(Endereco, new CookieContainerHandler(cookies), new CabecalhoCsrfHandler(cookies, Endereco));
        return new ClienteApi(http, cookies, Endereco);
    }

    /// <summary>Mesma sessão de outro cliente, mas sem copiar o token CSRF para o cabeçalho.</summary>
    public HttpClient CriarClienteSemCsrf(ClienteApi logado) =>
        CreateDefaultClient(Endereco, new CookieContainerHandler(logado.Cookies));

    /// <summary>Cria um convite direto no banco e devolve o token do link.</summary>
    public async Task<string> CriarConviteAsync(string email, DateTimeOffset? criadoEm = null, int dias = 7)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (convite, token) = Convite.Criar(email, TimeSpan.FromDays(dias), criadoEm ?? DateTimeOffset.UtcNow);
        db.Convites.Add(convite);
        await db.SaveChangesAsync();
        return token;
    }

    /// <summary>Cria uma conta por convite e devolve um cliente já logado nela.</summary>
    public const string SenhaPadrao = "uma senha bem longa";

    public Task<ClienteApi> CriarMestreLogadoAsync() => CriarMestreLogadoAsync(EmailUnico());

    public async Task<ClienteApi> CriarMestreLogadoAsync(string email)
    {
        const string senha = SenhaPadrao;
        var convite = await CriarConviteAsync(email);
        var cliente = CriarCliente();
        (await cliente.CadastrarAsync(email, senha, convite)).EnsureSuccessStatusCode();
        (await cliente.EntrarAsync(email, senha)).EnsureSuccessStatusCode();
        await cliente.PrepararCsrfAsync(); // token novo para a identidade que acabou de entrar
        return cliente;
    }

    /// <summary>Conta direto no banco, sem a API: prova que linhas foram apagadas de verdade.</summary>
    public async Task<int> ContarAsync(Func<AppDbContext, int> contagem)
    {
        await using var scope = Services.CreateAsyncScope();
        return contagem(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Lê direto no banco, sem a API: para achar um id que nenhuma rota devolve.</summary>
    public async Task<T> ConsultarAsync<T>(Func<AppDbContext, T> consulta)
    {
        await using var scope = Services.CreateAsyncScope();
        return consulta(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public static string EmailUnico() => $"mestre-{Guid.NewGuid():N}@exemplo.com";

    /// <summary>Copia o cookie XSRF-TOKEN para o cabeçalho, como faz o HttpClient do Angular.</summary>
    private sealed class CabecalhoCsrfHandler(CookieContainer cookies, Uri endereco) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method != HttpMethod.Get && cookies.GetCookies(endereco)[ProtecaoCsrf.NomeCookieToken] is { } token)
            {
                request.Headers.Add(ProtecaoCsrf.NomeCabecalho, token.Value);
            }

            return base.SendAsync(request, cancellationToken);
        }
    }
}

[CollectionDefinition(Nome)]
public sealed class ColecaoApi : ICollectionFixture<ApiFactory>
{
    public const string Nome = "API";
}
