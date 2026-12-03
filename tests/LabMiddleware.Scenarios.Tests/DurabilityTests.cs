using LabMiddleware.Application.Ingestion;
using LabMiddleware.Instruments.Bs200e.Ingestion;
using LabMiddleware.Instruments.Bs200e.Receiving;
using LabMiddleware.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// Durabilidad (doc 08 §2.2) con el receptor, el diario, la ingesta y PostgreSQL reales: nada de lo confirmado
/// se pierde y nada se guarda dos veces, aunque el proceso se corte o la base no responda.
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class DurabilityTests
{
    private const string RoutineMock = "01_167541_rutina.bin";
    private const int RoutineMockMessageCount = 12;

    // Alcanza para el reintento de la ingesta (5 s) con margen.
    private static readonly TimeSpan CatchUpTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan CatchUpPollInterval = TimeSpan.FromMilliseconds(200);

    [SetUp]
    public Task EmptyTablesAsync()
    {
        return TestDatabase.EmptyTablesAsync(DatabaseSetUp.Connections);
    }

    [Test]
    public async Task CutBetweenAckAndDatabase_IsRecoveredFromTheJournalOnlyOnce()
    {
        // El equipo recibió los 12 ACK, pero el proceso "se cortó" antes de que la ingesta guardara nada.
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        await host.SendAndCloseAsync(TestPaths.ReadMock(RoutineMock), RoutineMockMessageCount);

        // Al arrancar de nuevo, una ingesta nueva recorre el diario. Y otra vez, en un segundo reinicio.
        await NewIngestion(host.Options, NewStore()).ProcessPendingAsync(CancellationToken.None);
        await NewIngestion(host.Options, NewStore()).ProcessPendingAsync(CancellationToken.None);

        Counts counts = await CountRowsAsync();
        Assert.Multiple(() =>
        {
            Assert.That(counts.Messages, Is.EqualTo(RoutineMockMessageCount));
            Assert.That(counts.Results, Is.EqualTo(RoutineMockMessageCount));
            Assert.That(counts.Connections, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task CutInTheMiddleOfTheIngestion_LeavesEveryMessageOnce()
    {
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        await host.SendAndCloseAsync(TestPaths.ReadMock(RoutineMock), RoutineMockMessageCount);
        var cutAfterFive = new FlakyReceivedMessageStore(NewStore()) { FailAfterSavedMessages = 5 };
        bool firstRunFinished = await NewIngestion(host.Options, cutAfterFive).ProcessPendingAsync(CancellationToken.None);
        int savedBeforeTheCut = (await CountRowsAsync()).Messages;

        await NewIngestion(host.Options, NewStore()).ProcessPendingAsync(CancellationToken.None);

        Counts counts = await CountRowsAsync();
        Assert.Multiple(() =>
        {
            Assert.That(firstRunFinished, Is.False);
            Assert.That(savedBeforeTheCut, Is.EqualTo(5));
            Assert.That(counts.Messages, Is.EqualTo(RoutineMockMessageCount));
            Assert.That(counts.Results, Is.EqualTo(RoutineMockMessageCount));
        });
    }

    [Test]
    public async Task DatabaseDownDuringReception_AcksKeepComingAndItCatchesUpLater()
    {
        // R11: el ACK nunca espera a la base. Con la base "caída", el equipo recibe igual los 12 ACK.
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        var store = new FlakyReceivedMessageStore(NewStore()) { IsDown = true };
        using var stopIngestion = new CancellationTokenSource();
        Task ingestion = NewIngestion(host.Options, store).RunAsync(stopIngestion.Token);

        await host.SendAndCloseAsync(TestPaths.ReadMock(RoutineMock), RoutineMockMessageCount);
        await WaitUntilTheIngestionTriedAsync(store);
        int savedWhileDown = (await CountRowsAsync()).Messages;

        store.IsDown = false;
        int savedAfterwards = await WaitForSavedMessagesAsync(RoutineMockMessageCount);
        await stopIngestion.CancelAsync();
        await ingestion;

        Assert.That(savedWhileDown, Is.Zero);
        Assert.That(savedAfterwards, Is.EqualTo(RoutineMockMessageCount));
    }

    private static Bs200eJournalIngestion NewIngestion(Bs200eReceiverOptions options, IReceivedMessageStore store)
    {
        return new Bs200eJournalIngestion(options, store, TimeProvider.System, NullLogger<Bs200eJournalIngestion>.Instance);
    }

    /// <summary>El almacén real, con el rol del servicio (lab_app).</summary>
    private static ReceivedMessageStore NewStore()
    {
        var factory = new PooledDbContextFactory<LabDbContext>(LabDbContextOptions.Create(DatabaseSetUp.Connections.App));
        return new ReceivedMessageStore(factory);
    }

    /// <summary>Espera a que la ingesta haya intentado guardar con la base caída, para probar de verdad el reintento.</summary>
    private static async Task WaitUntilTheIngestionTriedAsync(FlakyReceivedMessageStore store)
    {
        DateTime deadline = DateTime.UtcNow + CatchUpTimeout;

        while (store.RejectedCallCount == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(CatchUpPollInterval);
        }

        Assert.That(store.RejectedCallCount, Is.GreaterThan(0), "La ingesta no intentó guardar mientras la base estaba caída.");
    }

    private static async Task<int> WaitForSavedMessagesAsync(int expected)
    {
        DateTime deadline = DateTime.UtcNow + CatchUpTimeout;
        int saved = (await CountRowsAsync()).Messages;

        while (saved < expected && DateTime.UtcNow < deadline)
        {
            await Task.Delay(CatchUpPollInterval);
            saved = (await CountRowsAsync()).Messages;
        }

        return saved;
    }

    private static async Task<Counts> CountRowsAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        int messages = await db.RawMessages.CountAsync();
        int results = await db.ReceivedResults.CountAsync();
        int connections = await db.Connections.CountAsync();
        return new Counts(messages, results, connections);
    }

    private sealed record Counts(int Messages, int Results, int Connections);
}
