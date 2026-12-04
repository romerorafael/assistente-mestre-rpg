using System.Threading.RateLimiting;
using AssistenteMestre.Api.Infraestrutura;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Contas;

public sealed class ContasOpcoes
{
    public const string Secao = "Contas";

    /// <summary>Endereço do front-end usado no link do convite.</summary>
    public string UrlPublica { get; set; } = "https://localhost:7218";

    public int DiasValidadeConvite { get; set; } = 7;

    public int DiasSessao { get; set; } = 7;

    /// <summary>Tentativas de login e cadastro por minuto, por endereço IP.</summary>
    public int TentativasPorMinuto { get; set; } = 10;
}

public static class ContasServicos
{
    public const string PoliticaTentativas = "tentativas-de-conta";
    public const string NomeCookieSessao = "assistente.sessao";

    public static IServiceCollection AddContas(this IServiceCollection services)
    {
        services.AddOptions<ContasOpcoes>().BindConfiguration(ContasOpcoes.Secao);

        services
            .AddIdentityCore<Usuario>(identity =>
            {
                // NIST 800-63B: comprimento protege mais que exigir símbolos.
                identity.Password.RequiredLength = 10;
                identity.Password.RequireDigit = false;
                identity.Password.RequireLowercase = false;
                identity.Password.RequireUppercase = false;
                identity.Password.RequireNonAlphanumeric = false;
                identity.Password.RequiredUniqueChars = 4;

                identity.User.RequireUniqueEmail = true;

                identity.Lockout.MaxFailedAccessAttempts = 5;
                identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                identity.Lockout.AllowedForNewUsers = true;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddErrorDescriber<ErrosIdentityEmPortugues>();

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services
            .AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
            .Configure<IOptions<ContasOpcoes>>((cookie, contas) =>
        {
            cookie.Cookie.Name = NomeCookieSessao;
            cookie.Cookie.HttpOnly = true; // o JavaScript não lê: protege contra roubo por XSS
            cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            cookie.Cookie.SameSite = SameSiteMode.Strict;
            cookie.ExpireTimeSpan = TimeSpan.FromDays(contas.Value.DiasSessao);
            cookie.SlidingExpiration = true;

            // Uma API responde com status, não com redirecionamento para tela de login.
            cookie.Events.OnRedirectToLogin = contexto =>
            {
                contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            cookie.Events.OnRedirectToAccessDenied = contexto =>
            {
                contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
        services.AddAuthorization();

        services.AddRateLimiter(limitador =>
        {
            limitador.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limitador.AddPolicy(PoliticaTentativas, contexto =>
                RateLimitPartition.GetFixedWindowLimiter(
                    contexto.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = contexto.RequestServices
                            .GetRequiredService<IOptions<ContasOpcoes>>().Value.TentativasPorMinuto,
                        Window = TimeSpan.FromMinutes(1),
                    }));
        });

        return services;
    }
}
