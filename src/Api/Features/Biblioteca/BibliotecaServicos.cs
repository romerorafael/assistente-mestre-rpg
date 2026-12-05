namespace AssistenteMestre.Api.Features.Biblioteca;

public static class BibliotecaServicos
{
    public static IServiceCollection AddBiblioteca(this IServiceCollection services)
    {
        services.AddOptions<BibliotecaOpcoes>().BindConfiguration(BibliotecaOpcoes.Secao);
        services.AddSingleton<IArmazenamentoDeArquivos, ArmazenamentoEmDisco>();
        services.AddSingleton<SinalDeProcessamento>();
        services.AddHostedService<ProcessadorDeLivros>();
        return services;
    }
}
