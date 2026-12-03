using System.Net;
using System.Net.Sockets;
using LabMiddleware.Instruments.Bs200e.Journal;
using LabMiddleware.Instruments.Bs200e.Receiving;
using Microsoft.Extensions.Logging.Abstractions;

namespace LabMiddleware.Instruments.Bs200e.Tests.TestData;

/// <summary>
/// Levanta un receptor real en un puerto libre, con el diario en una carpeta temporal propia.
/// Al terminar lo detiene y borra la carpeta.
/// </summary>
internal sealed class ReceiverTestHost : IAsyncDisposable
{
    private static readonly TimeSpan JournalWaitTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan JournalPollInterval = TimeSpan.FromMilliseconds(20);

    private readonly Bs200eTcpReceiver _receiver;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _running;

    private ReceiverTestHost(string journalFolder, Bs200eTcpReceiver receiver, FixedTimeProvider clock)
    {
        JournalFolder = journalFolder;
        _receiver = receiver;
        Clock = clock;

        _receiver.Start();
        _running = _receiver.RunAsync(_stop.Token);
    }

    public string JournalFolder { get; }

    public FixedTimeProvider Clock { get; }

    public int Port => _receiver.Port;

    /// <param name="allowedAddresses">IP autorizadas; por defecto, solo 127.0.0.1.</param>
    /// <param name="journalFolder">Carpeta del diario; por defecto, una carpeta temporal nueva.</param>
    public static ReceiverTestHost Start(string[]? allowedAddresses = null, string? journalFolder = null)
    {
        string folder = journalFolder ?? Path.Combine(Path.GetTempPath(), "lab-middleware-tests", Guid.NewGuid().ToString("N"));
        var options = new Bs200eReceiverOptions
        {
            ListenAddress = "127.0.0.1",
            ListenPort = 0,
            AllowedAddresses = [.. allowedAddresses ?? ["127.0.0.1"]],
            JournalFolder = folder,
        };
        var clock = new FixedTimeProvider(new DateTime(2026, 12, 2, 10, 0, 0));
        var receiver = new Bs200eTcpReceiver(options, clock, NullLogger<Bs200eTcpReceiver>.Instance);

        return new ReceiverTestHost(folder, receiver, clock);
    }

    public async Task<TcpClient> ConnectAsync()
    {
        var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, Port);
        return client;
    }

    /// <summary>Lee el diario del equipo. Si todavía no hay archivo, devuelve un resultado vacío.</summary>
    public JournalReadResult ReadJournal()
    {
        string deviceFolder = Path.Combine(JournalFolder, Bs200eTcpReceiver.DeviceName);
        if (!Directory.Exists(deviceFolder))
        {
            return new JournalReadResult([], 0);
        }

        string[] files = Directory.GetFiles(deviceFolder, "*.jsonl");
        if (files.Length == 0)
        {
            return new JournalReadResult([], 0);
        }

        return JournalReader.Read(files.Single());
    }

    /// <summary>
    /// Espera a que el diario tenga al menos <paramref name="count"/> registros. Hace falta cuando
    /// no hay un ACK que avise que el receptor ya terminó (pedazos, mensajes sin ACK).
    /// </summary>
    public async Task<JournalReadResult> WaitForJournalEntriesAsync(int count)
    {
        DateTime deadline = DateTime.UtcNow + JournalWaitTimeout;
        JournalReadResult journal = ReadJournal();

        while (journal.Entries.Count < count && DateTime.UtcNow < deadline)
        {
            await Task.Delay(JournalPollInterval);
            journal = ReadJournal();
        }

        return journal;
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _running;
        _receiver.Dispose();
        _stop.Dispose();

        if (Directory.Exists(JournalFolder))
        {
            Directory.Delete(JournalFolder, recursive: true);
        }
    }
}
