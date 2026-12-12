namespace AssistenteMestre.Api.Features.Preparacao;

public static class PreparacaoServicos
{
    public static IServiceCollection AddPreparacao(this IServiceCollection services)
    {
        services.AddOptions<PreparacaoOpcoes>().BindConfiguration(PreparacaoOpcoes.Secao);
        return services;
    }
}
