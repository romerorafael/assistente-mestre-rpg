using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace AssistenteMestre.Api.Infraestrutura;

public static class BancoDeDados
{
    /// <summary>
    /// Aplica as migrations pendentes ao iniciar. Serve porque só existe uma instância
    /// da API (ADR 0011); com várias, duas poderiam migrar ao mesmo tempo.
    /// </summary>
    public static async Task AtualizarAsync(IServiceProvider services)
    {
        // O build gera o openapi.json executando o app pela ferramenta GetDocument.Insider.
        // Nesse caso não há banco (por exemplo, no CI) e nem é preciso.
        if (Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider")
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }
}
