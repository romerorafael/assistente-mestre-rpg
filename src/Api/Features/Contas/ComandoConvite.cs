using System.Globalization;
using AssistenteMestre.Api.Infraestrutura;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Contas;

/// <summary>
/// Cria convites pela linha de comando, já que o MVP não tem tela de administração:
/// <c>dotnet run --project src/Api -- convite criar email@exemplo.com [--dias 7]</c>
/// </summary>
public static class ComandoConvite
{
    public static bool EhComando(string[] args) => args is ["convite", ..];

    public static async Task<int> ExecutarAsync(IServiceProvider services, string[] args)
    {
        if (args is not ["convite", "criar", var email, .. var resto])
        {
            Console.Error.WriteLine("Uso: convite criar <email> [--dias N]");
            return 2;
        }

        await using var scope = services.CreateAsyncScope();
        var opcoes = scope.ServiceProvider.GetRequiredService<IOptions<ContasOpcoes>>().Value;
        var dias = opcoes.DiasValidadeConvite;
        if (resto is ["--dias", var textoDias] && !int.TryParse(textoDias, CultureInfo.InvariantCulture, out dias))
        {
            Console.Error.WriteLine("--dias precisa ser um número inteiro.");
            return 2;
        }

        var relogio = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        (Convite convite, string token) criado;
        try
        {
            criado = Convite.Criar(email, TimeSpan.FromDays(dias), relogio.GetUtcNow());
        }
        catch (ArgumentOutOfRangeException)
        {
            Console.Error.WriteLine("--dias precisa ser maior que zero.");
            return 2;
        }
        catch (ArgumentException)
        {
            Console.Error.WriteLine("E-mail inválido.");
            return 2;
        }

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Convites.Add(criado.convite);
        await db.SaveChangesAsync();

        var link = $"{opcoes.UrlPublica.TrimEnd('/')}/cadastro?convite={criado.token}";
        Console.WriteLine($"Convite para {criado.convite.Email}, válido até {criado.convite.ExpiraEm.ToLocalTime():dd/MM/yyyy HH:mm}.");
        Console.WriteLine("Envie este link ao convidado (ele não poderá ser exibido de novo):");
        Console.WriteLine(link);
        return 0;
    }
}
