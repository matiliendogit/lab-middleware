using LabMiddleware.Application.Cross;

namespace LabMiddleware.Host.Receiving;

/// <summary>
/// Corre el cruce mientras corre el programa (H8). Va aparte del receptor: si el cruce o la base fallan,
/// reintenta, y la recepción del equipo sigue confirmando (R11).
/// </summary>
public sealed class CrossService(CrossWorker worker) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return worker.RunAsync(stoppingToken);
    }
}
