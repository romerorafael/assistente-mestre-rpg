using Microsoft.AspNetCore.Antiforgery;

namespace AssistenteMestre.Api.Infraestrutura;

/// <summary>
/// Proteção contra CSRF no padrão que o HttpClient do Angular entende:
/// a API grava o token no cookie legível XSRF-TOKEN e o Angular o devolve no
/// cabeçalho X-XSRF-TOKEN. Outro site não lê o cookie, então não forja o cabeçalho.
/// </summary>
public static class ProtecaoCsrf
{
    public const string NomeCookieToken = "XSRF-TOKEN";
    public const string NomeCabecalho = "X-XSRF-TOKEN";

    public static IServiceCollection AddProtecaoCsrf(this IServiceCollection services) =>
        services.AddAntiforgery(opcoes =>
        {
            opcoes.HeaderName = NomeCabecalho;
            opcoes.Cookie.Name = "assistente.antiforgery";
            opcoes.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            opcoes.Cookie.SameSite = SameSiteMode.Strict;
        });

    /// <summary>
    /// Em toda leitura da API, renova o token. O token é ligado ao usuário, então
    /// depois do login ou logout o cliente faz um GET (por exemplo /api/contas/eu)
    /// para receber um token válido para a nova identidade.
    /// </summary>
    public static IApplicationBuilder UseTokenCsrfNasLeituras(this IApplicationBuilder app) =>
        app.Use(async (contexto, proximo) =>
        {
            if (HttpMethods.IsGet(contexto.Request.Method) && contexto.Request.Path.StartsWithSegments("/api"))
            {
                var antiforgery = contexto.RequestServices.GetRequiredService<IAntiforgery>();
                var tokens = antiforgery.GetAndStoreTokens(contexto);
                contexto.Response.Cookies.Append(NomeCookieToken, tokens.RequestToken!, new CookieOptions
                {
                    HttpOnly = false, // o Angular precisa ler
                    Secure = true,
                    SameSite = SameSiteMode.Strict,
                    Path = "/",
                });
            }

            await proximo(contexto);
        });

    /// <summary>
    /// Exige o token em toda requisição que altera dados (POST, PUT, PATCH, DELETE).
    /// </summary>
    public static RouteGroupBuilder ValidarCsrf(this RouteGroupBuilder grupo)
    {
        grupo.MapGet("/csrf", () => TypedResults.NoContent())
            .WithTags("Segurança")
            .WithSummary("Entrega o token CSRF no cookie XSRF-TOKEN.");

        grupo.AddEndpointFilter(async (contexto, proximo) =>
        {
            var http = contexto.HttpContext;
            if (AlteraDados(http.Request.Method))
            {
                var antiforgery = http.RequestServices.GetRequiredService<IAntiforgery>();
                if (!await antiforgery.IsRequestValidAsync(http))
                {
                    return TypedResults.Problem(
                        statusCode: StatusCodes.Status400BadRequest,
                        title: "Token de segurança ausente ou inválido. Recarregue a página.");
                }
            }

            return await proximo(contexto);
        });

        return grupo;
    }

    private static bool AlteraDados(string metodo) =>
        !(HttpMethods.IsGet(metodo) || HttpMethods.IsHead(metodo) || HttpMethods.IsOptions(metodo) || HttpMethods.IsTrace(metodo));
}
