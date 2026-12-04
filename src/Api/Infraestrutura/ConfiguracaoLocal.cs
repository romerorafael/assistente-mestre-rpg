using Microsoft.Extensions.Configuration.Json;

namespace AssistenteMestre.Api.Infraestrutura;

public static class ConfiguracaoLocal
{
    public const string Arquivo = "appsettings.Local.json";

    /// <summary>
    /// Insere appsettings.Local.json (não versionado) logo após o último appsettings*.json.
    /// Adicioná-lo no fim faria ele vencer até variáveis de ambiente e linha de comando.
    /// </summary>
    public static void Adicionar(ConfigurationManager configuracao, IHostEnvironment ambiente)
    {
        var fontes = configuracao.Sources;
        var ultimoAppSettings = fontes
            .Select((fonte, indice) => (fonte, indice))
            .LastOrDefault(f => f.fonte is JsonConfigurationSource { Path: { } caminho }
                && caminho.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase));

        var local = new JsonConfigurationSource
        {
            Path = Arquivo,
            Optional = true,
            ReloadOnChange = true,
            FileProvider = ambiente.ContentRootFileProvider,
        };

        fontes.Insert(ultimoAppSettings.fonte is null ? fontes.Count : ultimoAppSettings.indice + 1, local);
    }
}
