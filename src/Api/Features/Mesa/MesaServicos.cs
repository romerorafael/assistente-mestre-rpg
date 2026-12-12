namespace AssistenteMestre.Api.Features.Mesa;

public static class MesaServicos
{
    public static IServiceCollection AddMesa(this IServiceCollection services)
    {
        services.AddOptions<MesaOpcoes>().BindConfiguration(MesaOpcoes.Secao);
        return services;
    }
}
