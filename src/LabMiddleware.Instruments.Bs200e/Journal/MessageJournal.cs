using System.Globalization;

namespace LabMiddleware.Instruments.Bs200e.Journal;

/// <summary>
/// Diario de solo agregado: guarda cada mensaje en disco, con escritura forzada, antes del ACK (R8, R12).
/// Un archivo por día calendario del host: <c>{carpeta}/{equipo}/AAAA-MM-DD.jsonl</c> (doc 04 §2.2).
/// Nunca se edita ni se borra un registro.
/// </summary>
public sealed class MessageJournal : IDisposable
{
    private const string FileDateFormat = "yyyy-MM-dd";
    private const string FileExtension = ".jsonl";

    private readonly string _deviceFolder;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private FileStream? _openFile;
    private string? _openFilePath;

    public MessageJournal(string journalFolder, string deviceName)
    {
        _deviceFolder = GetDeviceFolder(journalFolder, deviceName);
    }

    /// <summary>Carpeta donde quedan los archivos de este equipo.</summary>
    public string DeviceFolder => _deviceFolder;

    /// <summary>La carpeta de un equipo dentro de la carpeta del diario. La usan el diario y la ingesta.</summary>
    public static string GetDeviceFolder(string journalFolder, string deviceName)
    {
        return Path.Combine(journalFolder, deviceName);
    }

    /// <summary>
    /// Agrega un registro y no vuelve hasta que está en el disco. Si falla, tira la excepción:
    /// quien llama no tiene que confirmar el mensaje (R12).
    /// </summary>
    public async Task<JournalPosition> AppendAsync(JournalRecord record, CancellationToken cancellationToken)
    {
        byte[] line = JournalFormat.ToLine(record);

        // Varias conexiones pueden escribir a la vez: una línea por vez, para que no se mezclen.
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            FileStream file = GetFileFor(record.ReceivedAt);
            long offset = file.Position;

            await file.WriteAsync(line, CancellationToken.None);

            // R8: los bytes tienen que estar en el disco, no solo en la memoria de Windows, antes del ACK.
            file.Flush(flushToDisk: true);

            return new JournalPosition(_openFilePath!, offset);
        }
        catch
        {
            // Si la escritura quedó a medias, se cierra el archivo: al reabrirlo se separa la línea cortada.
            CloseOpenFile();
            throw;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void Dispose()
    {
        CloseOpenFile();
        _writeLock.Dispose();
    }

    /// <summary>Devuelve el archivo del día del registro, abriéndolo si hace falta.</summary>
    private FileStream GetFileFor(DateTimeOffset receivedAt)
    {
        string fileName = receivedAt.ToString(FileDateFormat, CultureInfo.InvariantCulture) + FileExtension;
        string filePath = Path.Combine(_deviceFolder, fileName);

        if (_openFile is not null && _openFilePath == filePath)
        {
            return _openFile;
        }

        CloseOpenFile();
        Directory.CreateDirectory(_deviceFolder);

        var file = new FileStream(filePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        SeparateCutLine(file);

        _openFile = file;
        _openFilePath = filePath;
        return file;
    }

    /// <summary>
    /// Si el archivo no termina en salto de línea (un apagón cortó la última escritura), agrega uno.
    /// Así el registro nuevo empieza en su propia línea y el cortado queda aislado como ilegible.
    /// Deja el archivo posicionado al final.
    /// </summary>
    private static void SeparateCutLine(FileStream file)
    {
        if (file.Length == 0)
        {
            return;
        }

        file.Seek(-1, SeekOrigin.End);
        int lastByte = file.ReadByte();
        if (lastByte != JournalFormat.LineFeed)
        {
            file.WriteByte(JournalFormat.LineFeed);
            file.Flush(flushToDisk: true);
        }

        file.Seek(0, SeekOrigin.End);
    }

    private void CloseOpenFile()
    {
        _openFile?.Dispose();
        _openFile = null;
        _openFilePath = null;
    }
}
