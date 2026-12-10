using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Infraestrutura.Ia;

public static class IaServicos
{
    public static IServiceCollection AddIa(this IServiceCollection services)
    {
        services.AddOptions<IaOpcoes>().BindConfiguration(IaOpcoes.Secao);
        // Um cliente só para as duas interfaces: mesma configuração de endereço e de espera.
        services.AddHttpClient<ClienteOllama>((provedor, http) =>
        {
            var ia = provedor.GetRequiredService<IOptions<IaOpcoes>>().Value;
            http.BaseAddress = ia.Endereco;
            // Com o texto lido aos pedaços, a espera vale até o Ollama começar a responder
            // (o que inclui carregar o modelo), não até o fim da resposta.
            http.Timeout = TimeSpan.FromSeconds(ia.SegundosDeEspera);
        });
        services.AddTransient<IGeradorDeVetores>(provedor => provedor.GetRequiredService<ClienteOllama>());
        services.AddTransient<IModeloDeLinguagem>(provedor => provedor.GetRequiredService<ClienteOllama>());
        return services;
    }
}
