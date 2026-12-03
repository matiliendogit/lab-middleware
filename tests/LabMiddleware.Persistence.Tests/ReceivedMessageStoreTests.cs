using System.Globalization;
using System.Security.Cryptography;
using LabMiddleware.Application.Ingestion;
using LabMiddleware.Persistence.Entities;
using LabMiddleware.Persistence.Tests.TestData;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace LabMiddleware.Persistence.Tests;

/// <summary>
/// Guardado de lo recibido en la capa inmutable (doc 03 §3), con el rol de aplicación, como el servicio.
/// Cada prueba corre con cultura invariante y con es-AR (R24).
/// </summary>
[TestFixture("")]
[TestFixture("es-AR")]
[Category(TestDatabase.Category)]
public class ReceivedMessageStoreTests
{
    private static readonly DateTimeOffset FirstOpening = SampleMessages.ReceivedAt;
    private static readonly DateTimeOffset SecondOpening = SampleMessages.ReceivedAt.AddMinutes(10);

    private readonly CultureInfo _cultureForThisFixture;
    private CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private ReceivedMessageStore _store = null!;

    public ReceivedMessageStoreTests(string cultureName)
    {
        _cultureForThisFixture = CultureInfo.GetCultureInfo(cultureName);
    }

    [SetUp]
    public async Task PrepareAsync()
    {
        _originalCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = _cultureForThisFixture;

        await TestDatabase.EmptyTablesAsync(DatabaseSetUp.Connections);
        var factory = new PooledDbContextFactory<LabDbContext>(LabDbContextOptions.Create(DatabaseSetUp.Connections.App));
        _store = new ReceivedMessageStore(factory);
    }

    [TearDown]
    public void RestoreOriginalCulture()
    {
        CultureInfo.CurrentCulture = _originalCulture;
    }

    // ---- Mensajes ----

    [Test]
    public async Task SaveMessage_Patient_KeepsTheExactBytesAckAndHash()
    {
        await _store.SaveMessageAsync(SampleMessages.PatientMessage(Guid.NewGuid()), CancellationToken.None);

        RawMessage saved = await ReadSingleMessageAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved.Bytes, Is.EqualTo(SampleMessages.MessageBytes));
            Assert.That(saved.AckBytes, Is.EqualTo(SampleMessages.AckBytes));
            Assert.That(saved.Sha256, Is.EqualTo(SHA256.HashData(SampleMessages.MessageBytes)));
        });
    }

    [Test]
    public async Task SaveMessage_Patient_KeepsTheSameInstantOfArrival()
    {
        await _store.SaveMessageAsync(SampleMessages.PatientMessage(Guid.NewGuid()), CancellationToken.None);

        RawMessage saved = await ReadSingleMessageAsync();
        Assert.That(saved.ReceivedAt, Is.EqualTo(SampleMessages.ReceivedAt));
    }

    [Test]
    public async Task SaveMessage_Patient_KeepsTheValueAsExactDecimalAndText()
    {
        await _store.SaveMessageAsync(SampleMessages.PatientMessage(Guid.NewGuid()), CancellationToken.None);

        ReceivedResult saved = await ReadSingleResultAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved.ValueDecimal, Is.EqualTo(0.85m));
            Assert.That(saved.ValueText, Is.EqualTo("0.85"));
            Assert.That(saved.ClockOffsetSeconds, Is.EqualTo(22.123m));
        });
    }

    [Test]
    public async Task SaveMessage_Patient_KeepsTheTestCodeAsExactText()
    {
        await _store.SaveMessageAsync(SampleMessages.PatientMessage(Guid.NewGuid()), CancellationToken.None);

        ReceivedResult saved = await ReadSingleResultAsync();
        Assert.That(saved.TestCode, Is.EqualTo("015"));
    }

    [Test]
    public async Task SaveMessage_Patient_KeepsWhatWasReadFromTheSampleIdentification()
    {
        await _store.SaveMessageAsync(SampleMessages.PatientMessage(Guid.NewGuid()), CancellationToken.None);

        ReceivedResult saved = await ReadSingleResultAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved.SampleIdentificationText, Is.EqualTo("167541 DIL 1/5"));
            Assert.That(saved.ProtocolNumber, Is.EqualTo("167541"));
            Assert.That(saved.ProtocolCandidates, Is.EqualTo(new[] { "167541" }));
            Assert.That(saved.DilutionText, Is.EqualTo("DIL 1/5"));
            Assert.That(saved.ProposedDilutionFactor, Is.EqualTo(5));
            Assert.That(saved.ParseIssues, Is.EqualTo(new[] { "InvalidSampleTime" }));
        });
    }

    [Test]
    public async Task SaveMessage_SamePositionTwice_KeepsOneRowAndSaysItWasAlreadySaved()
    {
        Guid connectionId = Guid.NewGuid();
        bool firstTime = await _store.SaveMessageAsync(SampleMessages.PatientMessage(connectionId), CancellationToken.None);

        bool secondTime = await _store.SaveMessageAsync(SampleMessages.PatientMessage(connectionId), CancellationToken.None);

        int messageCount = await CountAsync(db => db.RawMessages);
        int resultCount = await CountAsync(db => db.ReceivedResults);
        Assert.Multiple(() =>
        {
            Assert.That(firstTime, Is.True);
            Assert.That(secondTime, Is.False);
            Assert.That(messageCount, Is.EqualTo(1));
            Assert.That(resultCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task SaveMessage_SamePositionInAnotherFile_IsAnotherMessage()
    {
        Guid connectionId = Guid.NewGuid();
        await _store.SaveMessageAsync(SampleMessages.PatientMessage(connectionId), CancellationToken.None);

        await _store.SaveMessageAsync(
            SampleMessages.PatientMessage(connectionId, journalFile: "2026-12-04.jsonl"), CancellationToken.None);

        Assert.That(await CountAsync(db => db.RawMessages), Is.EqualTo(2));
    }

    [Test]
    public async Task SaveMessage_QualityControl_GoesOnlyToItsOwnTable()
    {
        await _store.SaveMessageAsync(SampleMessages.QualityControlMessage(Guid.NewGuid()), CancellationToken.None);

        int controlCount = await CountAsync(db => db.ReceivedQualityControls);
        int resultCount = await CountAsync(db => db.ReceivedResults);
        Assert.Multiple(() =>
        {
            Assert.That(controlCount, Is.EqualTo(1));
            Assert.That(resultCount, Is.Zero);
        });
    }

    [Test]
    public async Task SaveMessage_Fragment_IsSavedWithoutResults()
    {
        await _store.SaveMessageAsync(SampleMessages.Fragment(Guid.NewGuid()), CancellationToken.None);

        RawMessage saved = await ReadSingleMessageAsync();
        int resultCount = await CountAsync(db => db.ReceivedResults);
        Assert.Multiple(() =>
        {
            Assert.That(saved.ParseStatus, Is.EqualTo(ParseStatus.NotApplicable));
            Assert.That(saved.RecordKind, Is.EqualTo("OutsideFrame"));
            Assert.That(resultCount, Is.Zero);
        });
    }

    [Test]
    public async Task SaveMessage_WithoutItsConnectionOpening_CreatesTheConnection()
    {
        Guid connectionId = Guid.NewGuid();

        await _store.SaveMessageAsync(SampleMessages.PatientMessage(connectionId), CancellationToken.None);

        DeviceConnection connection = await ReadConnectionAsync(connectionId);
        Assert.That(connection.OpenedAt, Is.EqualTo(SampleMessages.ReceivedAt));
    }

    // ---- Conexiones ----

    [Test]
    public async Task SaveConnectionClosed_KeepsTimeAndReason()
    {
        Guid connectionId = Guid.NewGuid();
        await _store.SaveConnectionOpenedAsync(SampleMessages.Opened(connectionId, FirstOpening), CancellationToken.None);

        await _store.SaveConnectionClosedAsync(
            SampleMessages.Closed(connectionId, SecondOpening, "cierre remoto"), CancellationToken.None);

        DeviceConnection connection = await ReadConnectionAsync(connectionId);
        Assert.Multiple(() =>
        {
            Assert.That(connection.ClosedAt, Is.EqualTo(SecondOpening));
            Assert.That(connection.CloseReason, Is.EqualTo("cierre remoto"));
        });
    }

    [Test]
    public async Task SaveConnectionOpened_WithAnOlderOneStillOpen_ClosesItWithoutRecordedClose()
    {
        Guid older = Guid.NewGuid();
        await _store.SaveConnectionOpenedAsync(SampleMessages.Opened(older, FirstOpening), CancellationToken.None);

        await _store.SaveConnectionOpenedAsync(SampleMessages.Opened(Guid.NewGuid(), SecondOpening), CancellationToken.None);

        DeviceConnection connection = await ReadConnectionAsync(older);
        Assert.Multiple(() =>
        {
            Assert.That(connection.ClosedAt, Is.EqualTo(SecondOpening));
            Assert.That(connection.CloseReason, Is.EqualTo(ReceivedMessageStore.NoCloseRecordedReason));
        });
    }

    [Test]
    public async Task SaveConnectionClosed_AfterNoCloseRecorded_KeepsTheRealReason()
    {
        Guid older = Guid.NewGuid();
        await _store.SaveConnectionOpenedAsync(SampleMessages.Opened(older, FirstOpening), CancellationToken.None);
        await _store.SaveConnectionOpenedAsync(SampleMessages.Opened(Guid.NewGuid(), SecondOpening), CancellationToken.None);

        await _store.SaveConnectionClosedAsync(
            SampleMessages.Closed(older, SecondOpening, "reemplazada por una conexión nueva"), CancellationToken.None);

        DeviceConnection connection = await ReadConnectionAsync(older);
        Assert.That(connection.CloseReason, Is.EqualTo("reemplazada por una conexión nueva"));
    }

    [Test]
    public async Task ConnectionEvents_SavedAgainInTheSameOrder_LeaveTheSameState()
    {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        await SaveFirstClosedThenSecondOpenAsync(first, second);

        await SaveFirstClosedThenSecondOpenAsync(first, second);

        DeviceConnection firstConnection = await ReadConnectionAsync(first);
        DeviceConnection secondConnection = await ReadConnectionAsync(second);
        int connectionCount = await CountAsync(db => db.Connections);
        Assert.Multiple(() =>
        {
            Assert.That(connectionCount, Is.EqualTo(2));
            Assert.That(firstConnection.CloseReason, Is.EqualTo("cierre remoto"));
            Assert.That(secondConnection.ClosedAt, Is.Null);
        });
    }

    private async Task SaveFirstClosedThenSecondOpenAsync(Guid first, Guid second)
    {
        await _store.SaveConnectionOpenedAsync(SampleMessages.Opened(first, FirstOpening), CancellationToken.None);
        await _store.SaveConnectionClosedAsync(
            SampleMessages.Closed(first, FirstOpening.AddMinutes(1), "cierre remoto"), CancellationToken.None);
        await _store.SaveConnectionOpenedAsync(SampleMessages.Opened(second, SecondOpening), CancellationToken.None);
    }

    private static async Task<RawMessage> ReadSingleMessageAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.RawMessages.SingleAsync();
    }

    private static async Task<ReceivedResult> ReadSingleResultAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.ReceivedResults.SingleAsync();
    }

    private static async Task<DeviceConnection> ReadConnectionAsync(Guid connectionId)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.Connections.SingleAsync(c => c.Id == connectionId);
    }

    private static async Task<int> CountAsync<TEntity>(Func<LabDbContext, IQueryable<TEntity>> table)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await table(db).CountAsync();
    }
}
