namespace AssistenteMestre.Api.Features.Consulta;

public static class ConsultaServicos
{
    public static IServiceCollection AddConsulta(this IServiceCollection services)
    {
        services.AddOptions<ConsultaOpcoes>().BindConfiguration(ConsultaOpcoes.Secao);
        services.AddScoped<BuscaHibrida>();
        return services;
    }
}
