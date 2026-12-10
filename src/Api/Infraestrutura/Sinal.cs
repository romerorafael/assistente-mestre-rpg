namespace AssistenteMestre.Api.Infraestrutura;

/// <summary>
/// Acorda um serviço em segundo plano na hora, sem esperar o próximo intervalo. Vários
/// avisos seguidos valem como um só: o serviço olha a fila inteira ao acordar.
/// </summary>
public abstract class Sinal : IDisposable
{
    private readonly SemaphoreSlim _sinal = new(0, 1);

    public void Avisar()
    {
        try
        {
            _sinal.Release();
        }
        catch (SemaphoreFullException)
        {
            // Já havia um aviso pendente.
        }
    }

    public Task EsperarAsync(TimeSpan limite, CancellationToken cancelamento) =>
        _sinal.WaitAsync(limite, cancelamento);

    public void Dispose()
    {
        _sinal.Dispose();
        GC.SuppressFinalize(this);
    }
}
