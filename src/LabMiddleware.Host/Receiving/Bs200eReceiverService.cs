using LabMiddleware.Instruments.Bs200e.Receiving;

namespace LabMiddleware.Host.Receiving;

/// <summary>
/// Corre el receptor del BS-200E mientras corre el programa. Si el puerto está ocupado,
/// el programa se detiene con el error en el registro, en vez de quedar andando sin recibir.
/// </summary>
public sealed class Bs200eReceiverService(Bs200eTcpReceiver receiver) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        receiver.Start();
        return receiver.RunAsync(stoppingToken);
    }
}
