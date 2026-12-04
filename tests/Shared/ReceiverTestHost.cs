using System.Net;
using System.Net.Sockets;
using LabMiddleware.Instruments.Bs200e.Journal;
using LabMiddleware.Instruments.Bs200e.Receiving;
using Microsoft.Extensions.Logging.Abstractions;

namespace LabMiddleware.TestSupport;

/// <summary>
/// Levanta un receptor real en un puerto libre, con el diario en una carpeta temporal propia.
/// Al terminar lo detiene y borra la carpeta.
/// </summary>
internal sealed class ReceiverTestHost : IAsyncDisposable
{
    private static readonly TimeSpan JournalWaitTimeout = TimeSpan.FromSeconds(5);

    // Como el equipo: "Lím tiem espe respu" = 5 s (doc 09 §3.4).
    private static readonly TimeSpan AckTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan JournalPollInterval = TimeSpan.FromMilliseconds(20);

    private readonly Bs200eTcpReceiver _receiver;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _running;

    private ReceiverTestHost(Bs200eReceiverOptions options, Bs200eTcpReceiver receiver, FixedTimeProvider clock)
    {
        Options = options;
        JournalFolder = options.JournalFolder;
        _receiver = receiver;
        Clock = clock;

        _receiver.Start();
        _running = _receiver.RunAsync(_stop.Token);
    }

    /// <summary>Las opciones del receptor: con ellas, la ingesta lee el mismo diario.</summary>
    public Bs200eReceiverOptions Options { get; }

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

        return new ReceiverTestHost(options, receiver, clock);
    }

    public async Task<TcpClient> ConnectAsync()
    {
        var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, Port);
        return client;
    }

    /// <summary>
    /// Como el equipo en una sesión: se conecta, manda los datos, espera cada ACK y cierra. Vuelve cuando
    /// el cierre ya está en el diario, así lo que venga después lee el diario completo.
    /// </summary>
    public async Task SendAndCloseAsync(byte[] data, int expectedAcks)
    {
        using (TcpClient client = await ConnectAsync())
        {
            var acks = new AckReader(client.GetStream());
            await client.GetStream().WriteAsync(data);

            for (int i = 0; i < expectedAcks; i++)
            {
                byte[]? ack = await acks.ReadNextAsync(AckTimeout);
                Assert.That(ack, Is.Not.Null, $"Faltó el ACK {i + 1} de {expectedAcks}.");
            }
        }

        await WaitForConnectionClosedAsync();
    }

    /// <summary>Lee el diario del equipo, con los eventos de conexión. Si todavía no hay archivo, devuelve un resultado vacío.</summary>
    public JournalReadResult ReadJournal()
    {
        string deviceFolder = Path.Combine(JournalFolder, Bs200eTcpReceiver.DeviceName);
        if (!Directory.Exists(deviceFolder))
        {
            return new JournalReadResult([], 0, 0);
        }

        string[] files = Directory.GetFiles(deviceFolder, "*.jsonl");
        if (files.Length == 0)
        {
            return new JournalReadResult([], 0, 0);
        }

        // Un archivo por día (AAAA-MM-DD.jsonl): el más nuevo es el de la sesión que se acaba de mandar.
        string newest = files.Order(StringComparer.Ordinal).Last();
        return JournalReader.Read(newest);
    }

    /// <summary>Lo recibido del equipo (mensajes y pedazos), sin las aperturas y cierres de conexión.</summary>
    public List<JournalEntry> ReadReceivedRecords()
    {
        return WithoutConnectionEvents(ReadJournal());
    }

    /// <summary>
    /// Espera a que el diario tenga al menos <paramref name="count"/> mensajes o pedazos. Hace falta cuando
    /// no hay un ACK que avise que el receptor ya terminó (pedazos, mensajes sin ACK).
    /// </summary>
    public async Task<List<JournalEntry>> WaitForReceivedRecordsAsync(int count)
    {
        JournalReadResult journal = await WaitForJournalAsync(read => WithoutConnectionEvents(read).Count >= count);
        return WithoutConnectionEvents(journal);
    }

    /// <summary>Espera a que el receptor guarde el cierre de una conexión (lo hace después de que el otro lado cierra).</summary>
    public Task<JournalReadResult> WaitForConnectionClosedAsync(int closedCount = 1)
    {
        return WaitForJournalAsync(read => CountKind(read, JournalRecordKind.ConnectionClosed) >= closedCount);
    }

    private async Task<JournalReadResult> WaitForJournalAsync(Func<JournalReadResult, bool> isReady)
    {
        DateTime deadline = DateTime.UtcNow + JournalWaitTimeout;
        JournalReadResult journal = ReadJournal();

        while (!isReady(journal) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(JournalPollInterval);
            journal = ReadJournal();
        }

        return journal;
    }

    private static List<JournalEntry> WithoutConnectionEvents(JournalReadResult journal)
    {
        var received = new List<JournalEntry>();
        foreach (JournalEntry entry in journal.Entries)
        {
            if (!JournalRecordKinds.IsConnectionEvent(entry.Record.Kind))
            {
                received.Add(entry);
            }
        }

        return received;
    }

    private static int CountKind(JournalReadResult journal, JournalRecordKind kind)
    {
        int count = 0;
        foreach (JournalEntry entry in journal.Entries)
        {
            if (entry.Record.Kind == kind)
            {
                count++;
            }
        }

        return count;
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
