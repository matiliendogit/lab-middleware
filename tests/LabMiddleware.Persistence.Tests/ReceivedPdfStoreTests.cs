using LabMiddleware.Application.Orders;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace LabMiddleware.Persistence.Tests;

/// <summary>Guardado de los PDF leídos en <c>pdf_document</c>, con el rol del servicio (H7b).</summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class ReceivedPdfStoreTests
{
    private static readonly byte[] SomeHash = [0x01, 0x02, 0x03, 0xFF];

    private static readonly ProtocolOrder SomeOrder = new(
        "167662",
        new DateOnly(2026, 11, 30),
        "7:53AM",
        new OrderPatient("GIMENEZ NORA DELIA", "63", "LAROSE JOHNSON", "SEMPRE"),
        ["UTI C5"],
        [
            new OrderedPractice("05", "ACIDO BASE NORMOGRAMA", []),
            new OrderedPractice("546", "IONOGRAMA", ["Na", "K"]),
            new OrderedPractice("001", "ACTO BIOQUIMICO", []),
        ]);

    private ReceivedPdfStore _store = null!;

    [SetUp]
    public async Task PrepareAsync()
    {
        await TestDatabase.EmptyTablesAsync(DatabaseSetUp.Connections);
        var factory = new PooledDbContextFactory<LabDbContext>(LabDbContextOptions.Create(DatabaseSetUp.Connections.App));
        _store = new ReceivedPdfStore(factory);
    }

    [Test]
    public async Task Save_SameHashTwice_KeepsOneRowAndSaysItWasAlreadySaved()
    {
        bool firstTime = await _store.SaveAsync(AcceptedPdf(), CancellationToken.None);

        bool secondTime = await _store.SaveAsync(AcceptedPdf() with { FileName = "otro nombre.pdf" }, CancellationToken.None);

        int rows = await CountAsync();
        Assert.Multiple(() =>
        {
            Assert.That(firstTime, Is.True);
            Assert.That(secondTime, Is.False);
            Assert.That(rows, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Exists_AfterSaving_IsTrueOnlyForThatHash()
    {
        await _store.SaveAsync(AcceptedPdf(), CancellationToken.None);

        bool sameHash = await _store.ExistsAsync(SomeHash, CancellationToken.None);
        bool otherHash = await _store.ExistsAsync([0x09], CancellationToken.None);

        Assert.That(sameHash, Is.True);
        Assert.That(otherHash, Is.False);
    }

    [Test]
    public async Task Save_Accepted_KeepsTheOrderWithItsCodesAsText()
    {
        await _store.SaveAsync(AcceptedPdf(), CancellationToken.None);

        PdfDocument saved = await ReadSingleAsync();
        ProtocolOrder order = ProtocolOrderJson.Deserialize(saved.OrderJson!);
        Assert.Multiple(() =>
        {
            Assert.That(saved.ProtocolNumber, Is.EqualTo("167662"));
            Assert.That(ProtocolOrderJson.Serialize(order), Is.EqualTo(ProtocolOrderJson.Serialize(SomeOrder)));
            Assert.That(order.Practices.Select(practice => practice.Code), Is.EqualTo(new[] { "05", "546", "001" }));
        });
    }

    [Test]
    public async Task Save_Rejected_KeepsTheReasonAndHasNoOrder()
    {
        ReceivedPdf rejected = AcceptedPdf() with
        {
            Status = ReceivedPdfStatus.Rejected,
            RejectionReasons = ["MissingPatient"],
            Order = null,
        };

        await _store.SaveAsync(rejected, CancellationToken.None);

        PdfDocument saved = await ReadSingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved.Status, Is.EqualTo(ReceivedPdfStatus.Rejected));
            Assert.That(saved.RejectionReasons, Is.EqualTo(new[] { "MissingPatient" }));
            Assert.That(saved.OrderJson, Is.Null);
            Assert.That(saved.ProtocolNumber, Is.Null);
        });
    }

    private static ReceivedPdf AcceptedPdf()
    {
        return new ReceivedPdf
        {
            FileName = "P 167662 GIMENEZ.pdf",
            OriginalPath = @"\\servidor\protocolos\P 167662 GIMENEZ.pdf",
            Sha256 = SomeHash,
            SizeBytes = 87156,
            ModifiedAt = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero),
            DetectedAt = new DateTimeOffset(2026, 11, 30, 7, 1, 2, TimeSpan.FromHours(-3)),
            CopyPath = "2026-11-30/010203ff.pdf",
            Status = ReceivedPdfStatus.Accepted,
            RejectionReasons = [],
            RejectionDetail = null,
            Warnings = [],
            Order = SomeOrder,
        };
    }

    private static async Task<PdfDocument> ReadSingleAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.PdfDocuments.SingleAsync();
    }

    private static async Task<int> CountAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.PdfDocuments.CountAsync();
    }
}
