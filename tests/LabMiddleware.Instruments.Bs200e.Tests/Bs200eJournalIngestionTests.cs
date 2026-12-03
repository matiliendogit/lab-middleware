using System.Globalization;
using LabMiddleware.Application.Ingestion;
using LabMiddleware.Instruments.Bs200e.Ingestion;
using LabMiddleware.Instruments.Bs200e.Journal;
using LabMiddleware.Instruments.Bs200e.Receiving;
using LabMiddleware.Instruments.Bs200e.Tests.TestData;
using Microsoft.Extensions.Logging.Abstractions;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// Ingesta: el diario es la cola (doc 02 §6). Sin base: el almacén es uno en memoria.
/// La durabilidad contra PostgreSQL está en LabMiddleware.Scenarios.Tests.
/// </summary>
[TestFixture]
public class Bs200eJournalIngestionTests
{
    private const string RoutineMock = "01_167541_rutina.bin";
    private const int RoutineMockMessageCount = 12;

    [Test]
    public async Task Ingestion_RoutineMockJournal_SavesTheTwelveMessagesInOrder()
    {
        await using ReceiverTestHost host = await ReceiveRoutineMockAsync();
        var store = new InMemoryReceivedMessageStore();

        await NewIngestion(host.Options, store).ProcessPendingAsync(CancellationToken.None);

        string[] expectedIds = Enumerable.Range(1, RoutineMockMessageCount).Select(n => n.ToString(CultureInfo.InvariantCulture)).ToArray();
        Assert.That(store.Messages.Select(message => message.MessageControlId), Is.EqualTo(expectedIds));
    }

    [Test]
    public async Task Ingestion_RoutineMockJournal_SavesTheOpeningAndTheCloseOfTheConnection()
    {
        await using ReceiverTestHost host = await ReceiveRoutineMockAsync();
        var store = new InMemoryReceivedMessageStore();

        await NewIngestion(host.Options, store).ProcessPendingAsync(CancellationToken.None);

        Assert.That(store.OpenedConnections, Has.Count.EqualTo(1));
        Assert.That(store.ClosedConnections.Single().CloseReason, Is.EqualTo("cierre remoto"));
    }

    [Test]
    public async Task Ingestion_AfterARestart_ReadsTheJournalAgainButSavesNothingTwice()
    {
        // Doc 02 §4: al arrancar se vuelve a recorrer el diario completo; lo que ya está guardado se saltea.
        await using ReceiverTestHost host = await ReceiveRoutineMockAsync();
        var store = new InMemoryReceivedMessageStore();
        await NewIngestion(host.Options, store).ProcessPendingAsync(CancellationToken.None);

        await NewIngestion(host.Options, store).ProcessPendingAsync(CancellationToken.None);

        Assert.That(store.SaveMessageCallCount, Is.EqualTo(2 * RoutineMockMessageCount));
        Assert.That(store.Messages, Has.Count.EqualTo(RoutineMockMessageCount));
    }

    [Test]
    public async Task Ingestion_SecondPassWithoutNewRecords_DoesNotReadTheFileAgain()
    {
        await using ReceiverTestHost host = await ReceiveRoutineMockAsync();
        var store = new InMemoryReceivedMessageStore();
        Bs200eJournalIngestion ingestion = NewIngestion(host.Options, store);
        await ingestion.ProcessPendingAsync(CancellationToken.None);

        await ingestion.ProcessPendingAsync(CancellationToken.None);

        Assert.That(store.SaveMessageCallCount, Is.EqualTo(RoutineMockMessageCount));
    }

    [Test]
    public async Task Ingestion_WhenTheStoreFails_ReportsItAndCatchesUpLaterInOrder()
    {
        await using ReceiverTestHost host = await ReceiveRoutineMockAsync();
        var memory = new InMemoryReceivedMessageStore();
        var store = new FlakyReceivedMessageStore(memory) { IsDown = true };
        Bs200eJournalIngestion ingestion = NewIngestion(host.Options, store);
        bool upToDateWhileDown = await ingestion.ProcessPendingAsync(CancellationToken.None);

        store.IsDown = false;
        bool upToDateAfterwards = await ingestion.ProcessPendingAsync(CancellationToken.None);

        string[] expectedIds = Enumerable.Range(1, RoutineMockMessageCount).Select(n => n.ToString(CultureInfo.InvariantCulture)).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(upToDateWhileDown, Is.False);
            Assert.That(upToDateAfterwards, Is.True);
            Assert.That(memory.Messages.Select(message => message.MessageControlId), Is.EqualTo(expectedIds));
        });
    }

    [Test]
    public async Task Ingestion_LineStillBeingWritten_IsSavedOnTheNextPass()
    {
        string folder = NewTemporaryFolder();
        try
        {
            byte[] line = await WriteOneJournalLineAsync(Path.Combine(folder, "origen"));
            string journalFile = Path.Combine(folder, "diario", Bs200eTcpReceiver.DeviceName, "2026-12-02.jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(journalFile)!);
            var store = new InMemoryReceivedMessageStore();
            Bs200eJournalIngestion ingestion = NewIngestion(new Bs200eReceiverOptions { JournalFolder = Path.Combine(folder, "diario") }, store);
            await File.WriteAllBytesAsync(journalFile, line[..^10]);
            await ingestion.ProcessPendingAsync(CancellationToken.None);
            int savedWhileIncomplete = store.Messages.Count;

            await AppendAsync(journalFile, line[^10..]);
            await ingestion.ProcessPendingAsync(CancellationToken.None);

            Assert.That(savedWhileIncomplete, Is.Zero);
            Assert.That(store.Messages, Has.Count.EqualTo(1));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static Bs200eJournalIngestion NewIngestion(Bs200eReceiverOptions options, IReceivedMessageStore store)
    {
        return new Bs200eJournalIngestion(options, store, TimeProvider.System, NullLogger<Bs200eJournalIngestion>.Instance);
    }

    /// <summary>Recibe el mock 01 completo (12 ACK) y cierra la conexión, hasta que el cierre queda en el diario.</summary>
    private static async Task<ReceiverTestHost> ReceiveRoutineMockAsync()
    {
        ReceiverTestHost host = ReceiverTestHost.Start();
        await host.SendAndCloseAsync(TestPaths.ReadMock(RoutineMock), RoutineMockMessageCount);
        return host;
    }

    /// <summary>Escribe un registro con el diario real y devuelve su línea, para copiarla a medias.</summary>
    private static async Task<byte[]> WriteOneJournalLineAsync(string journalFolder)
    {
        var record = new JournalRecord(
            new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.FromHours(-3)),
            Guid.NewGuid(),
            "127.0.0.1",
            50123,
            JournalRecordKind.Message,
            BaseDocumentMessages.ControlMessage);

        JournalPosition position;
        using (var journal = new MessageJournal(journalFolder, Bs200eTcpReceiver.DeviceName))
        {
            position = await journal.AppendAsync(record, CancellationToken.None);
        }

        return await File.ReadAllBytesAsync(position.FilePath);
    }

    private static async Task AppendAsync(string path, byte[] bytes)
    {
        await using var file = new FileStream(path, FileMode.Append, FileAccess.Write);
        await file.WriteAsync(bytes);
    }

    private static string NewTemporaryFolder()
    {
        return Path.Combine(Path.GetTempPath(), "lab-middleware-tests", Guid.NewGuid().ToString("N"));
    }
}
