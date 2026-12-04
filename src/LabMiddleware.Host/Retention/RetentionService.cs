using LabMiddleware.Domain.Retention;
using LabMiddleware.Instruments.Bs200e.Journal;
using LabMiddleware.Instruments.Bs200e.Receiving;
using LabMiddleware.Orders.Pdf.Ingestion;
using LabMiddleware.Persistence;

namespace LabMiddleware.Host.Retention;

/// <summary>
/// Corre la purga de retención (H12, D20): una vez al arrancar, por si la PC estuvo apagada a la hora de inicio, y
/// después al comienzo de cada jornada. Repetirla no cambia nada, así que no hace falta recordar la última.
/// </summary>
public sealed class RetentionService(
    RetentionPurge purge,
    RetentionOptions options,
    RetentionStatus status,
    Bs200eReceiverOptions receiverOptions,
    PdfFolderOptions pdfOptions,
    TimeProvider clock,
    ILogger<RetentionService> logger) : BackgroundService
{
    // Si la base no responde, se reintenta más tarde; la recepción del equipo no depende de esto (R11).
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        TimeOnly workdayStart = options.ParseWorkdayStart();
        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan wait = await TryPurgeAsync(workdayStart, stoppingToken) ? UntilNextWorkday(workdayStart) : RetryDelay;
            await Task.Delay(wait, clock, stoppingToken);
        }
    }

    private async Task<bool> TryPurgeAsync(TimeOnly workdayStart, CancellationToken cancellationToken)
    {
        try
        {
            DateTimeOffset now = clock.GetLocalNow();
            DateTime localCutoff = Workday.PurgeCutoff(now.DateTime, workdayStart);
            var cutoff = new DateTimeOffset(localCutoff, clock.LocalTimeZone.GetUtcOffset(localCutoff));

            // La jornada se cuenta en hora local, pero la base solo acepta UTC (Npgsql).
            var request = new PurgeRequest(
                cutoff.ToUniversalTime(),
                now.AddHours(-pdfOptions.MaxFileAgeHours).ToUniversalTime(),
                MessageJournal.GetDeviceFolder(receiverOptions.ResolveJournalFolder(), Bs200eTcpReceiver.DeviceName),
                pdfOptions.ResolveCopyFolder());

            PurgeReport report = await purge.PurgeAsync(request, cancellationToken);
            status.OverdueCount = report.OverdueCount;

            // Doc 03 §6: un evento técnico por purga, sin datos de pacientes.
            List<string> deletedRows = report.DeletedRows.Where(r => r.Value > 0).Select(r => $"{r.Key} {r.Value}").ToList();
            string rows = deletedRows.Count == 0 ? "ninguna" : string.Join(", ", deletedRows);
            logger.LogInformation(
                "Purga de retención hasta {Cutoff:dd/MM/yyyy HH:mm}: filas borradas {Rows}; archivos {Files}; sin resolver y vencidos {Overdue}.",
                localCutoff, rows, report.DeletedFiles, report.OverdueCount);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "La purga de retención falló; se reintenta en {Delay}.", RetryDelay);
            return false;
        }
    }

    private TimeSpan UntilNextWorkday(TimeOnly workdayStart)
    {
        DateTime localNow = clock.GetLocalNow().DateTime;
        return Workday.NextStart(localNow, workdayStart) - localNow;
    }
}
