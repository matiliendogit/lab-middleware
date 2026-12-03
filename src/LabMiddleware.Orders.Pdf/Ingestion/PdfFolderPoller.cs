using System.Globalization;
using System.Security.Cryptography;
using LabMiddleware.Application.Orders;
using LabMiddleware.Orders.Pdf.Reading;
using Microsoft.Extensions.Logging;

namespace LabMiddleware.Orders.Pdf.Ingestion;

/// <summary>
/// Sondea la carpeta compartida de PDF (doc 05 §3; D17). Por cada PDF nuevo o cambiado, cuando está estable:
/// lo lee una vez, calcula el SHA-256, guarda la copia local, lo interpreta y lo guarda en la base.
/// Nunca mueve ni borra nada de la carpeta, que es del LIS.
/// </summary>
public sealed class PdfFolderPoller
{
    private const string PdfPattern = "*.pdf";
    private const string CopyDayFormat = "yyyy-MM-dd";

    private readonly PdfFolderOptions _options;
    private readonly string _folder;
    private readonly string _copyFolder;
    private readonly ProtocolNumberLength _numberLength;
    private readonly IReceivedPdfStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PdfFolderPoller> _logger;

    // Tamaño y fecha de cada archivo en la vuelta anterior: si no cambiaron, el archivo está estable (D17).
    private readonly Dictionary<string, FileSnapshot> _previousSnapshots = new(StringComparer.OrdinalIgnoreCase);

    // Lo ya procesado, para no releerlo en cada vuelta. Está solo en memoria: al arrancar, la base saltea por hash.
    private readonly Dictionary<string, FileSnapshot> _processed = new(StringComparer.OrdinalIgnoreCase);

    private bool _isFolderUnavailable;
    private bool _isFailing;

    public PdfFolderPoller(
        PdfFolderOptions options, IReceivedPdfStore store, TimeProvider timeProvider, ILogger<PdfFolderPoller> logger)
    {
        List<string> errors = options.FindErrors();
        if (errors.Count > 0)
        {
            throw new ArgumentException("Configuración de la carpeta de PDF inválida: " + string.Join(" ", errors), nameof(options));
        }

        _options = options;
        _folder = options.ResolveFolder();
        _copyFolder = options.ResolveCopyFolder();
        _numberLength = new ProtocolNumberLength(options.ProtocolNumberMinDigits, options.ProtocolNumberMaxDigits);
        _store = store;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Cómo estaba la carpeta en la última vuelta, para la barra de estado (doc 07 §2.1); null antes de la primera.</summary>
    public PdfFolderStatus? LastStatus { get; private set; }

    /// <summary>Sondea hasta que se cancela.</summary>
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Sondeo de PDF en {Folder} cada {Seconds} s. Copias en {CopyFolder}.", _folder, _options.PollIntervalSeconds, _copyFolder);
        TimeSpan pollInterval = TimeSpan.FromSeconds(_options.PollIntervalSeconds);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await ProcessPendingAsync(stoppingToken);
                await Task.Delay(pollInterval, _timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Sondeo de PDF detenido.");
        }
    }

    /// <summary>
    /// Una vuelta. Lo que falla (la carpeta, un archivo, la base) se registra y se reintenta en la vuelta
    /// siguiente: nunca se marca como procesado algo que no quedó guardado.
    /// </summary>
    public async Task ProcessPendingAsync(CancellationToken cancellationToken)
    {
        string[]? files = ListPdfFiles();
        LastStatus = new PdfFolderStatus(IsAvailable: files is not null, _timeProvider.GetUtcNow());
        if (files is null)
        {
            return;
        }

        try
        {
            foreach (string path in files)
            {
                await ProcessFileIfReadyAsync(path, cancellationToken);
            }

            ReportRecoveredIfItWasFailing();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // No se traga: queda registrado. Lo más común es que la base no responda; se reintenta en la próxima vuelta.
            ReportFailure(exception);
        }
    }

    /// <summary>Los PDF de la carpeta, o null si la carpeta no está disponible (se avisa una sola vez).</summary>
    private string[]? ListPdfFiles()
    {
        try
        {
            string[] files = Directory.GetFiles(_folder, PdfPattern);
            ReportFolderAvailableIfItWasNot();
            return files;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Doc 05 §3: si la carpeta no está disponible, se avisa; la recepción del equipo sigue igual.
            ReportFolderUnavailable(exception);
            return null;
        }
    }

    private async Task ProcessFileIfReadyAsync(string path, CancellationToken cancellationToken)
    {
        var file = new FileInfo(path);
        if (!file.Exists)
        {
            // Lo borraron o lo movieron entre que se listó la carpeta y ahora.
            return;
        }

        var snapshot = new FileSnapshot(file.Length, file.LastWriteTimeUtc);

        if (IsOlderThanTheWindow(snapshot) || WasAlreadyProcessed(path, snapshot))
        {
            return;
        }

        bool isStable = IsStableSinceThePreviousPoll(path, snapshot);
        if (!isStable)
        {
            return;
        }

        byte[]? content = TryReadWithoutWriters(path);
        if (content is null)
        {
            return;
        }

        await ProcessContentAsync(file, snapshot, content, cancellationToken);
        _processed[path] = snapshot;
    }

    private bool IsOlderThanTheWindow(FileSnapshot snapshot)
    {
        DateTime oldestAccepted = _timeProvider.GetUtcNow().UtcDateTime.AddHours(-_options.MaxFileAgeHours);
        return snapshot.LastWriteTimeUtc < oldestAccepted;
    }

    private bool WasAlreadyProcessed(string path, FileSnapshot snapshot)
    {
        return _processed.TryGetValue(path, out FileSnapshot? processed) && processed == snapshot;
    }

    /// <summary>D17: mismo tamaño y misma fecha en dos vueltas seguidas. La primera vez que se ve, todavía no.</summary>
    private bool IsStableSinceThePreviousPoll(string path, FileSnapshot snapshot)
    {
        bool isStable = _previousSnapshots.TryGetValue(path, out FileSnapshot? previous) && previous == snapshot;
        _previousSnapshots[path] = snapshot;
        return isStable;
    }

    /// <summary>
    /// Lee el archivo entero, sin permitir que otro lo escriba mientras tanto. Si alguien lo tiene abierto para
    /// escribir (el LIS imprimiéndolo), no se lee y se intenta en la próxima vuelta (D17).
    /// </summary>
    private byte[]? TryReadWithoutWriters(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
        catch (IOException exception)
        {
            _logger.LogDebug(exception, "PDF {Path} en uso: se lee en la próxima vuelta.", path);
            return null;
        }
    }

    /// <summary>Hash, copia, lectura y guardado. Si el hash ya estaba guardado, no hace nada más (D17).</summary>
    private async Task ProcessContentAsync(FileInfo file, FileSnapshot snapshot, byte[] content, CancellationToken cancellationToken)
    {
        byte[] sha256 = SHA256.HashData(content);
        if (await _store.ExistsAsync(sha256, cancellationToken))
        {
            return;
        }

        DateTimeOffset detectedAt = _timeProvider.GetLocalNow();
        string copyPath = WriteCopy(content, sha256, detectedAt);

        // Doc 05 §3: se interpreta lo mismo que se copió.
        DateOnly today = DateOnly.FromDateTime(detectedAt.DateTime);
        ProtocolPdfReadResult result = ProtocolPdfReader.Read(content, file.Name, today, _numberLength);

        ReceivedPdf pdf = ToReceivedPdf(file, snapshot, sha256, detectedAt, copyPath, result);
        await _store.SaveAsync(pdf, cancellationToken);
        LogSaved(pdf);
    }

    /// <summary>
    /// Guarda la copia en <c>{CopyFolder}/AAAA-MM-DD/{hash}.pdf</c> y devuelve la ruta relativa. El nombre es el hash,
    /// así que escribirla otra vez da el mismo archivo. La carpeta por día sirve para la purga (H12).
    /// </summary>
    private string WriteCopy(byte[] content, byte[] sha256, DateTimeOffset detectedAt)
    {
        string day = detectedAt.ToString(CopyDayFormat, CultureInfo.InvariantCulture);
        string fileName = Convert.ToHexStringLower(sha256) + ".pdf";
        string dayFolder = Path.Combine(_copyFolder, day);
        string copyFile = Path.Combine(dayFolder, fileName);

        if (!File.Exists(copyFile))
        {
            Directory.CreateDirectory(dayFolder);
            File.WriteAllBytes(copyFile, content);
        }

        return $"{day}/{fileName}";
    }

    private static ReceivedPdf ToReceivedPdf(
        FileInfo file, FileSnapshot snapshot, byte[] sha256, DateTimeOffset detectedAt, string copyPath, ProtocolPdfReadResult result)
    {
        return new ReceivedPdf
        {
            FileName = file.Name,
            OriginalPath = file.FullName,
            Sha256 = sha256,
            SizeBytes = snapshot.Length,
            ModifiedAt = new DateTimeOffset(snapshot.LastWriteTimeUtc, TimeSpan.Zero),
            DetectedAt = detectedAt,
            CopyPath = copyPath,
            Status = result.IsAccepted ? ReceivedPdfStatus.Accepted : ReceivedPdfStatus.Rejected,
            RejectionReasons = ToTexts(result.RejectionReasons),
            RejectionDetail = result.ErrorDetail,
            Warnings = ToTexts(result.Warnings),
            Order = result.Order,
        };
    }

    private static List<string> ToTexts<TValue>(IReadOnlyList<TValue> values)
        where TValue : struct, Enum
    {
        var texts = new List<string>();
        foreach (TValue value in values)
        {
            texts.Add(value.ToString());
        }

        return texts;
    }

    /// <summary>Sin el nombre del archivo: suele traer el apellido del paciente (doc 05 §1).</summary>
    private void LogSaved(ReceivedPdf pdf)
    {
        if (pdf.Status == ReceivedPdfStatus.Accepted)
        {
            _logger.LogInformation("PDF aceptado: protocolo {Number}, copia {CopyPath}.", pdf.Order?.ProtocolNumber, pdf.CopyPath);
            return;
        }

        _logger.LogWarning(
            "PDF rechazado ({Reasons}), copia {CopyPath}. Queda para revisión.",
            string.Join(", ", pdf.RejectionReasons), pdf.CopyPath);
    }

    private void ReportFolderUnavailable(Exception exception)
    {
        if (_isFolderUnavailable)
        {
            return;
        }

        _isFolderUnavailable = true;
        _logger.LogWarning(exception, "La carpeta de PDF {Folder} no está disponible. Se reintenta en cada vuelta.", _folder);
    }

    private void ReportFolderAvailableIfItWasNot()
    {
        if (!_isFolderUnavailable)
        {
            return;
        }

        _isFolderUnavailable = false;
        _logger.LogInformation("La carpeta de PDF {Folder} volvió a estar disponible.", _folder);
    }

    /// <summary>Se registra una vez al empezar a fallar, no en cada vuelta, para no llenar el registro.</summary>
    private void ReportFailure(Exception exception)
    {
        if (_isFailing)
        {
            return;
        }

        _isFailing = true;
        _logger.LogError(exception, "No se pudo procesar la carpeta de PDF. Se reintenta en la próxima vuelta.");
    }

    private void ReportRecoveredIfItWasFailing()
    {
        if (!_isFailing)
        {
            return;
        }

        _isFailing = false;
        _logger.LogInformation("La carpeta de PDF se volvió a procesar sin errores.");
    }

    private sealed record FileSnapshot(long Length, DateTime LastWriteTimeUtc);
}

/// <summary>Si la carpeta compartida respondió en una vuelta del sondeo, y cuándo.</summary>
public sealed record PdfFolderStatus(bool IsAvailable, DateTimeOffset PolledAt);
