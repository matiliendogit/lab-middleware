using LabMiddleware.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// La purga de retención (H12, D20) con el camino real: lo resuelto y viejo se borra con su diario y su PDF; lo que
/// sigue esperando protocolo se conserva y se avisa.
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class RetentionScenarioTests
{
    private const string WaitingMock = "02_167662_rutina_urgente.bin";

    private PipelineTestHost _pipeline = null!;

    [SetUp]
    public async Task StartPipelineAsync()
    {
        _pipeline = await PipelineTestHost.StartAsync();
    }

    [TearDown]
    public async Task StopPipelineAsync()
    {
        await _pipeline.DisposeAsync();
    }

    [Test]
    public async Task Purge_DeletesTheResolvedOldDay_AndKeepsWhatIsStillWaiting()
    {
        // Día 1: el 167541 completo, con su PDF. Día 2: el 167662 sin PDF, que queda esperando protocolo.
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendAsync(ScenarioMessages.RoutineMock(), ScenarioMessages.RoutineMessageCount);
        await _pipeline.CrossAsync();
        _pipeline.Clock.Advance(TimeSpan.FromDays(1));
        byte[] waiting = TestPaths.ReadMock(WaitingMock);
        int waitingCount = FramedMessageReader.SplitIntoMessages(waiting).Count;
        await _pipeline.SendAsync(waiting, waitingCount);
        string[] journalFiles = Directory.GetFiles(_pipeline.JournalDeviceFolder);

        PurgeReport report = await new RetentionPurge(DatabaseSetUp.Connections.Purge).PurgeAsync(LongAfterEverything(), CancellationToken.None);

        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        Assert.That(await db.Protocols.CountAsync(), Is.Zero, "El 167541 estaba resuelto y es viejo.");
        Assert.That(await db.PdfDocuments.CountAsync(), Is.Zero);
        Assert.That(await db.RawMessages.CountAsync(), Is.EqualTo(waitingCount), "Lo que espera protocolo no se purga (D20).");
        Assert.That(report.OverdueCount, Is.EqualTo(waitingCount));
        Assert.That(journalFiles, Has.Length.EqualTo(2));
        Assert.That(Directory.GetFiles(_pipeline.JournalDeviceFolder), Has.Length.EqualTo(1), "Se borra el diario del día purgado, no el otro.");
        Assert.That(Directory.GetFiles(_pipeline.PdfCopyFolder), Is.Empty);
    }

    [Test]
    public async Task Purge_OfSomethingRecent_DeletesNothing()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendAsync(ScenarioMessages.RoutineMock(), ScenarioMessages.RoutineMessageCount);
        await _pipeline.CrossAsync();
        var request = new PurgeRequest(DateTimeOffset.MinValue, DateTimeOffset.MinValue, _pipeline.JournalDeviceFolder, _pipeline.PdfCopyFolder);

        PurgeReport report = await new RetentionPurge(DatabaseSetUp.Connections.Purge).PurgeAsync(request, CancellationToken.None);

        Assert.That(report.DeletedRows.Values.Sum(), Is.Zero);
        Assert.That(report.DeletedFiles, Is.Zero);
    }

    /// <summary>Un límite posterior a todo: al reloj fijo del receptor y a la hora real (el PDF se lee con la hora real).</summary>
    private PurgeRequest LongAfterEverything()
    {
        DateTimeOffset fakeNow = _pipeline.Clock.GetUtcNow();
        DateTimeOffset latest = fakeNow > DateTimeOffset.UtcNow ? fakeNow : DateTimeOffset.UtcNow;
        DateTimeOffset cutoff = latest.AddDays(1);
        return new PurgeRequest(cutoff, cutoff, _pipeline.JournalDeviceFolder, _pipeline.PdfCopyFolder);
    }
}
