using LabMiddleware.Application.Ingestion;
using LabMiddleware.Instruments.Bs200e.Journal;
using LabMiddleware.Instruments.Bs200e.Receiving;
using Microsoft.Extensions.Logging;

namespace LabMiddleware.Instruments.Bs200e.Ingestion;

/// <summary>
/// Lleva a la base lo que el receptor guardó en el diario. El diario es la cola (doc 02 §6): esta clase lo lee
/// cada <see cref="PollInterval"/> y guarda lo nuevo. El receptor no la conoce ni la espera, así que el ACK
/// nunca depende de la base (R11).
/// <para>
/// Recuperación (doc 02 §4): al arrancar recorre todos los archivos desde el principio. Lo que ya estaba en la base
/// se saltea, así que un corte entre el ACK y la base se recupera, y nada se guarda dos veces.
/// </para>
/// </summary>
public sealed class Bs200eJournalIngestion
{
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    /// <summary>Cuánto esperar antes de reintentar si la base no responde.</summary>
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private const string JournalFilePattern = "*.jsonl";

    private readonly string _deviceFolder;
    private readonly IReceivedMessageStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<Bs200eJournalIngestion> _logger;

    // Hasta dónde se leyó cada archivo. Está solo en memoria: al arrancar empieza vacío y se recorre todo.
    private readonly Dictionary<string, long> _nextOffsetByFile = [];
    private bool _isFailing;

    public Bs200eJournalIngestion(
        Bs200eReceiverOptions options,
        IReceivedMessageStore store,
        TimeProvider timeProvider,
        ILogger<Bs200eJournalIngestion> logger)
    {
        _deviceFolder = MessageJournal.GetDeviceFolder(options.ResolveJournalFolder(), Bs200eTcpReceiver.DeviceName);
        _store = store;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Lee y guarda hasta que se cancela. Si la base falla, reintenta sin perder el lugar.</summary>
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Ingesta del {Device} leyendo el diario en {Folder}.", Bs200eTcpReceiver.DeviceName, _deviceFolder);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                bool isUpToDate = await ProcessPendingAsync(stoppingToken);
                TimeSpan wait = isUpToDate ? PollInterval : RetryDelay;
                await Task.Delay(wait, _timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Ingesta del {Device} detenida.", Bs200eTcpReceiver.DeviceName);
        }
    }

    /// <summary>
    /// Una vuelta: guarda lo nuevo de cada archivo del diario, en orden. Devuelve false si algo falló;
    /// en ese caso el error queda registrado y la próxima vuelta reintenta desde el mismo lugar.
    /// </summary>
    public async Task<bool> ProcessPendingAsync(CancellationToken cancellationToken)
    {
        try
        {
            foreach (string filePath in ListJournalFiles())
            {
                await ProcessFileAsync(filePath, cancellationToken);
            }

            ReportRecoveredIfItWasFailing();
            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // No se traga: queda registrado. Se reintenta porque lo más común es que la base no responda.
            ReportFailure(exception);
            return false;
        }
    }

    /// <summary>Archivos del diario de más viejo a más nuevo: el nombre es la fecha (AAAA-MM-DD.jsonl).</summary>
    private string[] ListJournalFiles()
    {
        if (!Directory.Exists(_deviceFolder))
        {
            return [];
        }

        string[] files = Directory.GetFiles(_deviceFolder, JournalFilePattern);
        Array.Sort(files, StringComparer.Ordinal);
        return files;
    }

    /// <summary>
    /// Guarda lo que el archivo tiene después de lo ya leído. La posición avanza recién al terminar el archivo:
    /// si algo falla a mitad, la próxima vuelta lo repite desde el mismo lugar y lo ya guardado se saltea.
    /// </summary>
    private async Task ProcessFileAsync(string filePath, CancellationToken cancellationToken)
    {
        long offset = _nextOffsetByFile.GetValueOrDefault(filePath);
        long length = new FileInfo(filePath).Length;
        if (length <= offset)
        {
            return;
        }

        JournalReadResult read = JournalReader.ReadFrom(filePath, offset);
        if (read.UnreadableLineCount > 0)
        {
            _logger.LogWarning(
                "Diario {File}: {Count} líneas ilegibles (probablemente cortadas por un apagón), salteadas.",
                Path.GetFileName(filePath), read.UnreadableLineCount);
        }

        int savedCount = 0;
        foreach (JournalEntry entry in read.Entries)
        {
            bool isNew = await SaveEntryAsync(entry, cancellationToken);
            if (isNew)
            {
                savedCount++;
            }
        }

        _nextOffsetByFile[filePath] = read.NextOffset;

        if (savedCount > 0)
        {
            _logger.LogInformation("Diario {File}: {Count} registros nuevos guardados en la base.", Path.GetFileName(filePath), savedCount);
        }
    }

    /// <summary>Guarda un registro. Devuelve true si era un mensaje o pedazo que todavía no estaba en la base.</summary>
    private async Task<bool> SaveEntryAsync(JournalEntry entry, CancellationToken cancellationToken)
    {
        JournalRecord record = entry.Record;

        switch (record.Kind)
        {
            case JournalRecordKind.ConnectionOpened:
                await _store.SaveConnectionOpenedAsync(ToConnectionEvent(record), cancellationToken);
                return false;
            case JournalRecordKind.ConnectionClosed:
                await _store.SaveConnectionClosedAsync(ToConnectionEvent(record), cancellationToken);
                return false;
            default:
                ReceivedMessage message = Bs200eRecordConverter.ToReceivedMessage(entry);
                return await _store.SaveMessageAsync(message, cancellationToken);
        }
    }

    private static ConnectionEvent ToConnectionEvent(JournalRecord record)
    {
        return new ConnectionEvent(
            Bs200eTcpReceiver.DeviceName,
            record.ConnectionId,
            record.RemoteAddress,
            record.RemotePort,
            record.ReceivedAt,
            record.CloseReason);
    }

    /// <summary>Se registra una vez al empezar a fallar, no en cada reintento, para no llenar el registro.</summary>
    private void ReportFailure(Exception exception)
    {
        if (_isFailing)
        {
            return;
        }

        _isFailing = true;
        _logger.LogError(
            exception,
            "No se pudo guardar el diario en la base. Se reintenta cada {Seconds} s; el receptor sigue confirmando (R11).",
            RetryDelay.TotalSeconds);
    }

    private void ReportRecoveredIfItWasFailing()
    {
        if (!_isFailing)
        {
            return;
        }

        _isFailing = false;
        _logger.LogInformation("La base volvió a responder: el diario está al día.");
    }
}
