using System.Security.Cryptography;
using System.Text;
using LabMiddleware.Application.Orders;
using LabMiddleware.Orders.Pdf.Ingestion;
using LabMiddleware.Orders.Pdf.Tests.TestData;
using Microsoft.Extensions.Logging.Abstractions;

namespace LabMiddleware.Orders.Pdf.Tests;

/// <summary>
/// Sondeo de la carpeta de PDF (doc 05 §3; D17), con carpetas temporales que hacen de carpeta compartida y de
/// carpeta de copias, y un almacén en memoria.
/// </summary>
[TestFixture]
public class PdfFolderPollerTests
{
    private string _root = string.Empty;
    private string _sharedFolder = string.Empty;
    private string _copyFolder = string.Empty;
    private InMemoryPdfStore _store = null!;
    private PdfFolderPoller _poller = null!;

    [SetUp]
    public void CreateFoldersAndPoller()
    {
        _root = Path.Combine(Path.GetTempPath(), "lab-middleware-tests", Guid.NewGuid().ToString("N"));
        _sharedFolder = Path.Combine(_root, "compartida");
        _copyFolder = Path.Combine(_root, "copias");
        Directory.CreateDirectory(_sharedFolder);

        _store = new InMemoryPdfStore();
        _poller = NewPoller(_sharedFolder);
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
    public async Task NewPdf_IsSavedOnTheSecondPollAndNotReadAgain()
    {
        // D17: el archivo tiene que estar igual en dos vueltas seguidas antes de leerlo.
        WriteSharedPdf("P 167662 GIMENEZ.pdf", MockProtocolPdf.Render(ExampleProtocols.Gimenez167662));

        await PollAsync();
        int savedAfterTheFirstPoll = _store.Saved.Count;
        await PollAsync();
        await PollAsync();

        Assert.That(savedAfterTheFirstPoll, Is.Zero);
        Assert.That(_store.Saved.Single().Order?.ProtocolNumber, Is.EqualTo("167662"));
        Assert.That(_store.ExistsCallCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SameContentUnderAnotherName_IsSavedOnceWithOneCopy()
    {
        byte[] pdf = MockProtocolPdf.Render(ExampleProtocols.Gimenez167662);
        WriteSharedPdf("P 167662 GIMENEZ.pdf", pdf);
        WriteSharedPdf("copia de P 167662 GIMENEZ.pdf", pdf);

        await PollTwiceAsync();

        Assert.That(_store.Saved, Has.Count.EqualTo(1));
        Assert.That(Directory.GetFiles(_copyFolder, "*.pdf", SearchOption.AllDirectories), Has.Length.EqualTo(1));
    }

    [Test]
    public async Task FileThatIsStillBeingCopied_WaitsUntilItStopsChanging()
    {
        byte[] pdf = MockProtocolPdf.Render(ExampleProtocols.Gimenez167662);
        string path = WriteSharedPdf("P 167662 GIMENEZ.pdf", pdf[..(pdf.Length / 2)]);
        await PollAsync();

        await File.WriteAllBytesAsync(path, pdf);
        await PollAsync();
        int savedWhileChanging = _store.Saved.Count;
        await PollAsync();

        Assert.That(savedWhileChanging, Is.Zero);
        Assert.That(_store.Saved.Single().Status, Is.EqualTo(ReceivedPdfStatus.Accepted));
    }

    [Test]
    public async Task FileOpenForWriting_IsReadOnlyAfterItIsClosed()
    {
        // El LIS todavía lo está escribiendo: alguien lo tiene abierto para escribir.
        string path = WriteSharedPdf("P 167662 GIMENEZ.pdf", MockProtocolPdf.Render(ExampleProtocols.Gimenez167662));
        int savedWhileOpen;
        using (new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            await PollTwiceAsync();
            savedWhileOpen = _store.Saved.Count;
        }

        await PollAsync();

        Assert.That(savedWhileOpen, Is.Zero);
        Assert.That(_store.Saved, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task FileOlderThanTheWindow_IsIgnored()
    {
        // Decisión de MATI (03/12): solo los PDF de las últimas 48 h.
        string path = WriteSharedPdf("P 167662 GIMENEZ.pdf", MockProtocolPdf.Render(ExampleProtocols.Gimenez167662));
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-49));

        await PollTwiceAsync();

        Assert.That(_store.Saved, Is.Empty);
    }

    [Test]
    public async Task TwoPrintsOfTheSameProtocol_AreTwoDocuments()
    {
        // Doc 05 §6: otra impresión cambia los bytes (la fecha interna del PDF). Decidir que es el mismo
        // contenido es del cruce (H8); acá se guardan las dos.
        byte[] firstPrint = MockProtocolPdf.Render(ExampleProtocols.Gimenez167662);
        byte[] secondPrint = [.. firstPrint, .. Encoding.ASCII.GetBytes("%otra impresion\n")];
        WriteSharedPdf("P 167662 GIMENEZ.pdf", firstPrint);
        WriteSharedPdf("P 167662 GIMENEZ (2).pdf", secondPrint);

        await PollTwiceAsync();

        Assert.That(_store.Saved, Has.Count.EqualTo(2));
        Assert.That(_store.Saved.Select(pdf => pdf.Order?.ProtocolNumber), Is.All.EqualTo("167662"));
    }

    [Test]
    public async Task UnreadablePdf_IsSavedAsRejectedWithItsReasonAndItsCopy()
    {
        WriteSharedPdf("roto.pdf", Encoding.ASCII.GetBytes("esto no es un PDF"));

        await PollTwiceAsync();

        ReceivedPdf saved = _store.Saved.Single();
        Assert.That(saved.Status, Is.EqualTo(ReceivedPdfStatus.Rejected));
        Assert.That(saved.RejectionReasons, Is.EqualTo(new[] { "Unreadable" }));
        Assert.That(saved.Order, Is.Null);
        Assert.That(File.Exists(Path.Combine(_copyFolder, saved.CopyPath)), Is.True);
    }

    [Test]
    public async Task Copy_HasTheSameBytesInAFolderOfTheDayNamedByTheHash()
    {
        byte[] pdf = MockProtocolPdf.Render(ExampleProtocols.Gimenez167662);
        WriteSharedPdf("P 167662 GIMENEZ.pdf", pdf);

        await PollTwiceAsync();

        ReceivedPdf saved = _store.Saved.Single();
        string expectedName = Convert.ToHexStringLower(SHA256.HashData(pdf)) + ".pdf";
        Assert.That(saved.CopyPath, Does.Match(@"^\d{4}-\d{2}-\d{2}/").And.EndWith(expectedName));
        Assert.That(File.ReadAllBytes(Path.Combine(_copyFolder, saved.CopyPath)), Is.EqualTo(pdf));
    }

    [Test]
    public async Task FolderThatDoesNotExist_IsReportedWithoutFailing()
    {
        // Doc 05 §3: si la carpeta no está, se avisa y se sigue; la recepción del equipo no se entera.
        PdfFolderPoller poller = NewPoller(Path.Combine(_root, "no-existe"));

        await poller.ProcessPendingAsync(CancellationToken.None);

        Assert.That(_store.Saved, Is.Empty);
    }

    [Test]
    public async Task StoreThatFails_IsRetriedOnTheNextPoll()
    {
        WriteSharedPdf("P 167662 GIMENEZ.pdf", MockProtocolPdf.Render(ExampleProtocols.Gimenez167662));
        _store.IsDown = true;
        await PollTwiceAsync();

        _store.IsDown = false;
        await PollAsync();

        Assert.That(_store.Saved, Has.Count.EqualTo(1));
    }

    private PdfFolderPoller NewPoller(string sharedFolder)
    {
        var options = new PdfFolderOptions { Folder = sharedFolder, CopyFolder = _copyFolder };
        return new PdfFolderPoller(options, _store, TimeProvider.System, NullLogger<PdfFolderPoller>.Instance);
    }

    private string WriteSharedPdf(string fileName, byte[] content)
    {
        string path = Path.Combine(_sharedFolder, fileName);
        File.WriteAllBytes(path, content);
        return path;
    }

    private Task PollAsync()
    {
        return _poller.ProcessPendingAsync(CancellationToken.None);
    }

    /// <summary>Dos vueltas: la primera ve el archivo y la segunda lo encuentra estable (D17).</summary>
    private async Task PollTwiceAsync()
    {
        await PollAsync();
        await PollAsync();
    }
}
