using System.Text;
using LabMiddleware.Application.Cross;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Orders.Pdf.Ingestion;
using LabMiddleware.Persistence;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// Protocolos virtuales (H8a; doc 05 §5 y §6): del PDF en la carpeta al protocolo con sus determinaciones, con el
/// sondeo, el cruce y PostgreSQL reales.
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class ProtocolScenarioTests
{
    private string _root = string.Empty;
    private string _sharedFolder = string.Empty;
    private PdfFolderPoller _poller = null!;
    private CrossWorker _cross = null!;

    [SetUp]
    public async Task PrepareAsync()
    {
        await TestDatabase.EmptyTablesAsync(DatabaseSetUp.Connections);
        _root = Path.Combine(Path.GetTempPath(), "lab-middleware-tests", Guid.NewGuid().ToString("N"));
        _sharedFolder = Path.Combine(_root, "compartida");
        Directory.CreateDirectory(_sharedFolder);

        var factory = new PooledDbContextFactory<LabDbContext>(LabDbContextOptions.Create(DatabaseSetUp.Connections.App));
        var options = new PdfFolderOptions { Folder = _sharedFolder, CopyFolder = Path.Combine(_root, "copias") };
        _poller = new PdfFolderPoller(options, new ReceivedPdfStore(factory), TimeProvider.System, NullLogger<PdfFolderPoller>.Instance);
        _cross = new CrossWorker(new CrossStore(factory, TimeProvider.System), new CrossOptions(), TimeProvider.System, NullLogger<CrossWorker>.Instance);
    }

    [TearDown]
    public void DeleteFolders()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Test]
    public async Task Pdf167541_CreatesItsProtocolWithFifteenDeterminationsInOrder()
    {
        await DropPdfAndProcessAsync("P 167541.pdf", MockProtocolPdf.Render(ExampleProtocols.Lezano167541));

        List<ProtocolDetermination> determinations = await ReadDeterminationsAsync("167541");

        Assert.That(determinations, Has.Count.EqualTo(15));
        Assert.That(determinations.Select(d => d.ItemOrder), Is.EqualTo(Enumerable.Range(1, 15)));
        Assert.That(determinations.Count(d => d.State == DeterminationState.Pending), Is.EqualTo(12));
        Assert.That(
            determinations.Where(d => d.State == DeterminationState.NotDoneByThisDevice).Select(d => d.PracticeCode),
            Is.EqualTo(new[] { "475", "1070", "711" }));
    }

    [Test]
    public async Task Pdf167662_HasTheChlorideAsDoneByAnotherDevice()
    {
        // Escenario 8 de doc 08 §2.3: el cloro lo hace otro equipo.
        await DropPdfAndProcessAsync("P 167662.pdf", MockProtocolPdf.Render(ExampleProtocols.Gimenez167662));

        List<ProtocolDetermination> determinations = await ReadDeterminationsAsync("167662");

        Assert.That(determinations, Has.Count.EqualTo(9));
        Assert.That(determinations.Count(d => d.State == DeterminationState.Pending), Is.EqualTo(4));
        Assert.That(determinations.Single(d => d.PracticeCode == "168").State, Is.EqualTo(DeterminationState.NotDoneByThisDevice));
    }

    [Test]
    public async Task Protocol_NeverKeepsTheNationalId()
    {
        await DropPdfAndProcessAsync("P 167541.pdf", MockProtocolPdf.Render(ExampleProtocols.Lezano167541));

        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        Protocol protocol = await db.Protocols.SingleAsync();
        Assert.That(protocol.PatientJson, Does.Contain("LEZANO").And.Not.Contain(ExampleProtocols.FakeNationalId));
    }

    [Test]
    public async Task ReprintWithTheSameRequest_RegistersThePdfAndCreatesNothing()
    {
        // Doc 05 §6: otra impresión cambia los bytes; aunque cambie la hora, el pedido es el mismo.
        await DropPdfAndProcessAsync("P 167541.pdf", MockProtocolPdf.Render(ExampleProtocols.Lezano167541));
        byte[] reprint = MockProtocolPdf.Render(ExampleProtocols.Lezano167541 with { Time = "9:02AM" });

        await DropPdfAndProcessAsync("P 167541 (2).pdf", reprint);

        Assert.That(await CountAsync(db => db.Protocols), Is.EqualTo(1));
        Assert.That(await RelationsAsync(), Is.EqualTo(new[] { ProtocolDocumentRelation.Created, ProtocolDocumentRelation.SameContent }));
        Assert.That(await CountAsync(db => db.ReviewCases), Is.Zero);
    }

    [Test]
    public async Task ReprintWithAnotherStudy_OpensACaseAndKeepsTheProtocolAsItWas()
    {
        await DropPdfAndProcessAsync("P 167541.pdf", MockProtocolPdf.Render(ExampleProtocols.Lezano167541));
        MockProtocol withLactate = ExampleProtocols.Lezano167541 with
        {
            Studies = [.. ExampleProtocols.Lezano167541.Studies, new MockStudy("592", "LACTATO")],
        };

        await DropPdfAndProcessAsync("P 167541 (2).pdf", MockProtocolPdf.Render(withLactate));

        Assert.That(await RelationsAsync(), Is.EqualTo(new[] { ProtocolDocumentRelation.Created, ProtocolDocumentRelation.ChangedContent }));
        Assert.That(await OpenCaseTypesAsync(), Is.EqualTo(new[] { nameof(ReviewCaseType.ProtocolReprintedWithChanges) }));
        Assert.That(await ReadDeterminationsAsync("167541"), Has.Count.EqualTo(15));
    }

    [Test]
    public async Task RejectedPdf_OpensACaseWithItsReason()
    {
        await DropPdfAndProcessAsync("roto.pdf", Encoding.ASCII.GetBytes("esto no es un PDF"));

        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        ReviewCase reviewCase = await db.ReviewCases.SingleAsync();
        Assert.That(reviewCase.Type, Is.EqualTo(nameof(ReviewCaseType.PdfRejected)));
        Assert.That(reviewCase.Reason, Is.EqualTo("Unreadable"));
        Assert.That(await CountAsync(context => context.Protocols), Is.Zero);
    }

    [Test]
    public async Task PracticeNotInTheCatalog_IsKeptAndOpensACase()
    {
        MockProtocol withNewPractice = ExampleProtocols.Gimenez167662 with
        {
            Studies = [.. ExampleProtocols.Gimenez167662.Studies, new MockStudy("9999", "PRACTICA NUEVA")],
        };

        await DropPdfAndProcessAsync("P 167662.pdf", MockProtocolPdf.Render(withNewPractice));

        List<ProtocolDetermination> determinations = await ReadDeterminationsAsync("167662");
        Assert.That(determinations.Single(d => d.PracticeCode == "9999").State, Is.EqualTo(DeterminationState.UnknownPractice));
        Assert.That(await OpenCaseTypesAsync(), Is.EqualTo(new[] { nameof(ReviewCaseType.UnknownPractice) }));
    }

    [Test]
    public async Task ProcessingAgain_DuplicatesNothing()
    {
        await DropPdfAndProcessAsync("P 167541.pdf", MockProtocolPdf.Render(ExampleProtocols.Lezano167541));
        await DropPdfAndProcessAsync("roto.pdf", Encoding.ASCII.GetBytes("esto no es un PDF"));

        await _cross.ProcessPendingAsync(CancellationToken.None);

        Assert.That(await CountAsync(db => db.Protocols), Is.EqualTo(1));
        Assert.That(await CountAsync(db => db.ProtocolDeterminations), Is.EqualTo(15));
        Assert.That(await CountAsync(db => db.ReviewCases), Is.EqualTo(1));
    }

    /// <summary>Deja el PDF en la carpeta, lo toma el sondeo (dos vueltas, D17) y corre una vuelta del cruce.</summary>
    private async Task DropPdfAndProcessAsync(string fileName, byte[] content)
    {
        await File.WriteAllBytesAsync(Path.Combine(_sharedFolder, fileName), content);
        await _poller.ProcessPendingAsync(CancellationToken.None);
        await _poller.ProcessPendingAsync(CancellationToken.None);

        bool crossSucceeded = await _cross.ProcessPendingAsync(CancellationToken.None);
        Assert.That(crossSucceeded, Is.True, "La vuelta del cruce falló.");
    }

    private static async Task<List<ProtocolDetermination>> ReadDeterminationsAsync(string protocolNumber)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        Protocol protocol = await db.Protocols.Include(p => p.Determinations).SingleAsync(p => p.Number == protocolNumber);
        return protocol.Determinations.OrderBy(d => d.ItemOrder).ToList();
    }

    private static async Task<List<ProtocolDocumentRelation>> RelationsAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.ProtocolDocuments.OrderBy(d => d.PdfDocumentId).Select(d => d.Relation).ToListAsync();
    }

    private static async Task<List<string>> OpenCaseTypesAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.ReviewCases.Where(c => c.Status == ReviewCaseStatus.Open).Select(c => c.Type).ToListAsync();
    }

    private static async Task<int> CountAsync<TEntity>(Func<LabDbContext, IQueryable<TEntity>> table)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await table(db).CountAsync();
    }
}
