using LabMiddleware.Orders.Pdf.Ingestion;

namespace LabMiddleware.Host.Receiving;

/// <summary>
/// Corre el sondeo de la carpeta de PDF mientras corre el programa (H7b). Va aparte del receptor del equipo:
/// si la carpeta o la base fallan, el sondeo reintenta y la recepción sigue igual.
/// </summary>
public sealed class PdfFolderService(PdfFolderPoller poller) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return poller.RunAsync(stoppingToken);
    }
}
