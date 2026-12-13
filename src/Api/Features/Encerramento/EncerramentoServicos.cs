namespace AssistenteMestre.Api.Features.Encerramento;

public static class EncerramentoServicos
{
    public static IServiceCollection AddEncerramento(this IServiceCollection services)
    {
        services.AddOptions<EncerramentoOpcoes>().BindConfiguration(EncerramentoOpcoes.Secao);
        return services;
    }
}
