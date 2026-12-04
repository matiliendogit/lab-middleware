using System.Text;
using LabMiddleware.Instruments.Bs200e.Journal;
using LabMiddleware.Instruments.Bs200e.Tests.TestData;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// Diario de solo agregado con escritura forzada (R8, R12; doc 04 §2.2).
/// </summary>
[TestFixture]
public class MessageJournalTests
{
    private const string DeviceName = "BS-200E";

    private string _journalFolder = string.Empty;

    [SetUp]
    public void CreateTemporaryFolder()
    {
        _journalFolder = Path.Combine(Path.GetTempPath(), "lab-middleware-tests", Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void DeleteTemporaryFolder()
    {
        if (Directory.Exists(_journalFolder))
        {
            Directory.Delete(_journalFolder, recursive: true);
        }
    }

    [Test]
    public async Task Append_ThenRead_ReturnsTheSameRecord()
    {
        JournalRecord record = CreateRecord(BaseDocumentMessages.ControlMessage);
        JournalPosition position;
        using (var journal = new MessageJournal(_journalFolder, DeviceName))
        {
            position = await journal.AppendAsync(record, CancellationToken.None);
        }

        JournalReadResult result = JournalReader.Read(position.FilePath);

        JournalRecord readRecord = result.Entries.Single().Record;
        Assert.That(readRecord.Bytes, Is.EqualTo(record.Bytes));
        Assert.That(readRecord with { Bytes = record.Bytes }, Is.EqualTo(record));
    }

    [Test]
    public async Task Append_UsesOneFilePerLocalDay()
    {
        var receivedAt = new DateTimeOffset(2026, 12, 2, 23, 59, 0, TimeSpan.FromHours(-3));
        JournalRecord record = CreateRecord(BaseDocumentMessages.ControlMessage) with { ReceivedAt = receivedAt };

        using var journal = new MessageJournal(_journalFolder, DeviceName);
        JournalPosition position = await journal.AppendAsync(record, CancellationToken.None);

        Assert.That(position.FilePath, Is.EqualTo(Path.Combine(_journalFolder, DeviceName, "2026-12-02.jsonl")));
    }

    [Test]
    public async Task Append_PositionIsWhereTheLineStarts()
    {
        using var journal = new MessageJournal(_journalFolder, DeviceName);
        JournalPosition first = await journal.AppendAsync(CreateRecord(BaseDocumentMessages.ControlMessage), CancellationToken.None);
        long lengthOfFirstLine = new FileInfo(first.FilePath).Length;

        JournalPosition second = await journal.AppendAsync(CreateRecord(BaseDocumentMessages.AckForMessage1), CancellationToken.None);

        Assert.That(first.Offset, Is.Zero);
        Assert.That(second.Offset, Is.EqualTo(lengthOfFirstLine));
    }

    [Test]
    public async Task Read_ReturnsTheSamePositionsAsAppend()
    {
        using var journal = new MessageJournal(_journalFolder, DeviceName);
        JournalPosition first = await journal.AppendAsync(CreateRecord(BaseDocumentMessages.ControlMessage), CancellationToken.None);
        JournalPosition second = await journal.AppendAsync(CreateRecord(BaseDocumentMessages.AckForMessage1), CancellationToken.None);

        JournalReadResult result = JournalReader.Read(first.FilePath);

        Assert.That(result.Entries.Select(entry => entry.Position), Is.EqualTo(new[] { first, second }));
    }

    [Test]
    public async Task Append_AfterACutLine_StartsANewLineAndReportsTheCutOne()
    {
        // Simula un apagón: el archivo termina con una línea a medio escribir.
        JournalPosition position;
        using (var journal = new MessageJournal(_journalFolder, DeviceName))
        {
            position = await journal.AppendAsync(CreateRecord(BaseDocumentMessages.ControlMessage), CancellationToken.None);
        }

        await File.AppendAllTextAsync(position.FilePath, "{\"receivedAt\":\"2026-12", Encoding.UTF8);

        using (var journal = new MessageJournal(_journalFolder, DeviceName))
        {
            await journal.AppendAsync(CreateRecord(BaseDocumentMessages.AckForMessage1), CancellationToken.None);
        }

        JournalReadResult result = JournalReader.Read(position.FilePath);

        Assert.That(result.Entries, Has.Count.EqualTo(2));
        Assert.That(result.UnreadableLineCount, Is.EqualTo(1));
    }

    [Test]
    public async Task ReadFrom_AnOffset_ReturnsOnlyTheLaterRecordsWithTheirPositions()
    {
        using var journal = new MessageJournal(_journalFolder, DeviceName);
        JournalPosition first = await journal.AppendAsync(CreateRecord(BaseDocumentMessages.ControlMessage), CancellationToken.None);
        JournalPosition second = await journal.AppendAsync(CreateRecord(BaseDocumentMessages.AckForMessage1), CancellationToken.None);

        JournalReadResult result = JournalReader.ReadFrom(first.FilePath, second.Offset);

        Assert.That(result.Entries.Select(entry => entry.Position), Is.EqualTo(new[] { second }));
        Assert.That(result.NextOffset, Is.EqualTo(new FileInfo(first.FilePath).Length));
    }

    [Test]
    public async Task Read_LineStillBeingWritten_IsNotReadNorCounted()
    {
        // La ingesta lee mientras el receptor escribe: una línea sin terminar queda para la próxima lectura.
        JournalPosition position;
        using (var journal = new MessageJournal(_journalFolder, DeviceName))
        {
            position = await journal.AppendAsync(CreateRecord(BaseDocumentMessages.ControlMessage), CancellationToken.None);
        }

        long completeLength = new FileInfo(position.FilePath).Length;
        await File.AppendAllTextAsync(position.FilePath, "{\"receivedAt\":\"2026-12", Encoding.UTF8);

        JournalReadResult result = JournalReader.Read(position.FilePath);

        Assert.That(result.Entries, Has.Count.EqualTo(1));
        Assert.That(result.UnreadableLineCount, Is.Zero);
        Assert.That(result.NextOffset, Is.EqualTo(completeLength));
    }

    [Test]
    public async Task Read_RecordOfAnOlderJournal_WithoutAckOrCloseReason_IsStillRead()
    {
        // Los diarios de desarrollo anteriores a H5b no tienen esos campos: se tienen que seguir leyendo.
        string folder = Path.Combine(_journalFolder, DeviceName);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "2026-12-02.jsonl");
        const string OldLine =
            "{\"receivedAt\":\"2026-12-02T10:30:15.123-03:00\",\"connectionId\":\"0f8fad5b-d9cb-469f-a165-70867728950e\"," +
            "\"remoteAddress\":\"127.0.0.1\",\"remotePort\":50123,\"kind\":\"Message\",\"bytes\":\"CwwN\"}\n";
        await File.WriteAllTextAsync(path, OldLine, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        JournalReadResult result = JournalReader.Read(path);

        Assert.That(result.Entries.Single().Record.Ack, Is.Null);
        Assert.That(result.UnreadableLineCount, Is.Zero);
    }

    [Test]
    public void Append_WhenTheFolderCannotBeCreated_Throws()
    {
        // Un archivo con el nombre de la carpeta del equipo: Windows no puede crear la carpeta.
        Directory.CreateDirectory(_journalFolder);
        File.WriteAllText(Path.Combine(_journalFolder, DeviceName), "no es una carpeta");
        using var journal = new MessageJournal(_journalFolder, DeviceName);

        Assert.That(
            async () => await journal.AppendAsync(CreateRecord(BaseDocumentMessages.ControlMessage), CancellationToken.None),
            Throws.InstanceOf<IOException>());
    }

    private static JournalRecord CreateRecord(byte[] bytes)
    {
        return new JournalRecord(
            ReceivedAt: new DateTimeOffset(2026, 12, 2, 10, 30, 15, 123, TimeSpan.FromHours(-3)),
            ConnectionId: Guid.NewGuid(),
            RemoteAddress: "127.0.0.1",
            RemotePort: 50123,
            Kind: JournalRecordKind.Message,
            Bytes: bytes);
    }
}
