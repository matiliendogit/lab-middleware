using LabMiddleware.Instruments.Bs200e.Ingestion;

namespace LabMiddleware.Host.Receiving;

/// <summary>
/// Corre la ingesta del diario del BS-200E mientras corre el programa (H5b). Va aparte del receptor:
/// si la base falla, la ingesta reintenta y el receptor sigue confirmando (R11).
/// </summary>
public sealed class Bs200eIngestionService(Bs200eJournalIngestion ingestion) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return ingestion.RunAsync(stoppingToken);
    }
}
