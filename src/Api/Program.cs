using System.Text.Json.Serialization;
using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Consulta;
using AssistenteMestre.Api.Features.Contas;
using AssistenteMestre.Api.Features.Encerramento;
using AssistenteMestre.Api.Features.Mesa;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.Features.RegrasDaCasa;
using AssistenteMestre.Api.Features.Sessoes;
using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Configuração local, fora do Git (senha do banco etc.). Entra logo depois dos
// appsettings versionados, para que variáveis de ambiente ainda possam sobrepô-la.
ConfiguracaoLocal.Adicionar(builder.Configuration, builder.Environment);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails(opcoes => opcoes.CustomizeProblemDetails = contexto =>
{
    if (contexto.ProblemDetails is HttpValidationProblemDetails)
    {
        contexto.ProblemDetails.Title = "Dados inválidos.";
    }
});
builder.Services.AddValidation();
// Enums viram texto no JSON ("Concluido" em vez de 2): o contrato fica legível e o
// cliente Angular gerado recebe um tipo com os valores possíveis. Números só como
// números: o padrão da web aceita "12" e faria o contrato dizer "number | string".
builder.Services.ConfigureHttpJsonOptions(opcoes =>
{
    opcoes.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    opcoes.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});
// 3.1 em vez do padrão 3.2: o gerador do cliente Angular ainda não lê a 3.2.
builder.Services.AddOpenApi(opcoes =>
{
    opcoes.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;

    // Um enum anulável (TipoDeElemento? na proposta) punha null na lista do enum compartilhado,
    // e o cliente gerado passava a aceitar null em todo campo desse tipo. O campo anulável já
    // diz "ou null" no oneOf dele; o enum fica só com os valores.
    opcoes.AddSchemaTransformer((esquema, _, _) =>
    {
        if (esquema.Enum is { Count: > 0 } valores)
        {
            for (var i = valores.Count - 1; i >= 0; i--)
            {
                if (valores[i] is null || valores[i]!.GetValueKind() == System.Text.Json.JsonValueKind.Null)
                {
                    valores.RemoveAt(i);
                }
            }
        }

        return Task.CompletedTask;
    });
});

// A configuração é lida quando o serviço é criado, não agora: assim os testes
// conseguem trocar a string de conexão.
builder.Services.AddDbContext<AppDbContext>((services, options) => options
    .UseNpgsql(services.GetRequiredService<IConfiguration>().GetConnectionString("Banco"), npgsql => npgsql.UseVector())
    .UseSnakeCaseNamingConvention());

builder.Services.AddContas();
builder.Services.AddIa();
builder.Services.AddBiblioteca();
builder.Services.AddConsulta();
builder.Services.AddPreparacao();
builder.Services.AddMesa();
builder.Services.AddEncerramento();
builder.Services.AddProtecaoCsrf();

var app = builder.Build();

// Linha de comando: `dotnet run --project src/Api -- convite criar email@exemplo.com`.
if (ComandoConvite.EhComando(args))
{
    await BancoDeDados.AtualizarAsync(app.Services);
    Environment.ExitCode = await ComandoConvite.ExecutarAsync(app.Services, args);
    return;
}

// Linha de comando: `dotnet run --project src/Api -- avaliacao busca gabarito.json --email ...`.
if (ComandoAvaliacao.EhComando(args))
{
    await BancoDeDados.AtualizarAsync(app.Services);
    Environment.ExitCode = await ComandoAvaliacao.ExecutarAsync(app.Services, args);
    return;
}

await BancoDeDados.AtualizarAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Front-end Angular compilado em wwwroot (uso real no notebook, sem `ng serve`).
// Vem antes do roteamento: se o fallback para index.html fosse escolhido primeiro,
// os arquivos .js e .css também voltariam como index.html.
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
// A ordem importa: o token CSRF depende do usuário (autenticação) e precisa ser
// entregue mesmo quando a autorização recusa a requisição com 401.
app.UseAuthentication();
app.UseTokenCsrfNasLeituras();
app.UseAuthorization();
app.UseRateLimiter();

var api = app.MapGroup("/api").ValidarCsrf();
api.MapContas();
api.MapBiblioteca();
api.MapConsulta();
api.MapCampanhas();
api.MapJogadores();
api.MapRegrasDaCasa();
api.MapElementos();
api.MapConversas();
api.MapPropostas();
api.MapSessoes();
api.MapMesa();
api.MapEncerramento();

// Rotas do Angular (/entrar, /cadastro...) devolvem index.html; /api/* nunca.
app.MapFallbackToFile("{*caminho:regex(^(?!api/).*$)}", "index.html");

app.Run();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
