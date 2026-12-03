using LabMiddleware.Orders.Pdf.Ingestion;
using LabMiddleware.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// Doc 11, H7: la idempotencia funciona con una carpeta local que simula la compartida, con el sondeo y
/// PostgreSQL reales.
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class PdfFolderScenarioTests
{
    private string _root = string.Empty;
    private string _sharedFolder = string.Empty;

    [SetUp]
    public async Task PrepareAsync()
    {
        await TestDatabase.EmptyTablesAsync(DatabaseSetUp.Connections);
        _root = Path.Combine(Path.GetTempPath(), "lab-middleware-tests", Guid.NewGuid().ToString("N"));
        _sharedFolder = Path.Combine(_root, "compartida");
        Directory.CreateDirectory(_sharedFolder);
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
    public async Task SharedFolderWithACopiedPdf_SavesEachContentOnceEvenAfterARestart()
    {
        byte[] lezano = MockProtocolPdf.Render(ExampleProtocols.Lezano167541);
        await File.WriteAllBytesAsync(Path.Combine(_sharedFolder, "P 167541 LEZANO.pdf"), lezano);
        await File.WriteAllBytesAsync(Path.Combine(_sharedFolder, "P 167662 GIMENEZ.pdf"), MockProtocolPdf.Render(ExampleProtocols.Gimenez167662));
        await File.WriteAllBytesAsync(Path.Combine(_sharedFolder, "copia de LEZANO.pdf"), lezano);

        await PollTwiceAsync(NewPoller());
        int afterTheFirstRun = await CountAsync();

        // Un sondeador nuevo no recuerda nada, como después de reiniciar el servicio: la base saltea por el hash.
        await PollTwiceAsync(NewPoller());
        int afterARestart = await CountAsync();

        Assert.That(afterTheFirstRun, Is.EqualTo(2));
        Assert.That(afterARestart, Is.EqualTo(2));
    }

    private PdfFolderPoller NewPoller()
    {
        var options = new PdfFolderOptions { Folder = _sharedFolder, CopyFolder = Path.Combine(_root, "copias") };
        var factory = new PooledDbContextFactory<LabDbContext>(LabDbContextOptions.Create(DatabaseSetUp.Connections.App));
        var store = new ReceivedPdfStore(factory);
        return new PdfFolderPoller(options, store, TimeProvider.System, NullLogger<PdfFolderPoller>.Instance);
    }

    private static async Task PollTwiceAsync(PdfFolderPoller poller)
    {
        await poller.ProcessPendingAsync(CancellationToken.None);
        await poller.ProcessPendingAsync(CancellationToken.None);
    }

    private static async Task<int> CountAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.PdfDocuments.CountAsync();
    }
}
