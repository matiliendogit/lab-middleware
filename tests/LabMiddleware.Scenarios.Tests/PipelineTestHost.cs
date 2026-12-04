using LabMiddleware.Application.Cross;
using LabMiddleware.Application.Editing;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Instruments.Bs200e.Ingestion;
using LabMiddleware.Instruments.Bs200e.Journal;
using LabMiddleware.Instruments.Bs200e.Receiving;
using LabMiddleware.Orders.Pdf.Ingestion;
using LabMiddleware.Persistence;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>Una determinación de un protocolo, como la ven las pruebas: práctica, ítem, estado y cuántos resultados tiene.</summary>
internal sealed record DeterminationView(string PracticeCode, string? PanelItem, DeterminationState State, int AssignedResults);

/// <summary>
/// Todo el camino real contra PostgreSQL: el receptor (con el reloj fijo de las pruebas), la ingesta del diario, el
/// sondeo de PDF y el cruce. Cada paso se corre a mano, así el orden de llegada lo decide la prueba (R16).
/// </summary>
internal sealed class PipelineTestHost : IAsyncDisposable
{
    private readonly ReceiverTestHost _receiver;
    private readonly Bs200eJournalIngestion _ingestion;
    private readonly PdfFolderPoller _pdfPoller;
    private readonly CrossWorker _cross;
    private readonly string _root;
    private readonly string _sharedFolder;

    private PipelineTestHost(ReceiverTestHost receiver, string root)
    {
        _receiver = receiver;
        _root = root;
        _sharedFolder = Path.Combine(root, "compartida");
        Directory.CreateDirectory(_sharedFolder);

        var factory = new PooledDbContextFactory<LabDbContext>(LabDbContextOptions.Create(DatabaseSetUp.Connections.App));
        _ingestion = new Bs200eJournalIngestion(receiver.Options, new ReceivedMessageStore(factory), receiver.Clock, NullLogger<Bs200eJournalIngestion>.Instance);

        // El sondeo usa el reloj real: la ventana de 48 h se compara con la fecha real de los archivos.
        PdfCopyFolder = Path.Combine(root, "copias");
        var pdfOptions = new PdfFolderOptions { Folder = _sharedFolder, CopyFolder = PdfCopyFolder };
        _pdfPoller = new PdfFolderPoller(pdfOptions, new ReceivedPdfStore(factory), TimeProvider.System, NullLogger<PdfFolderPoller>.Instance);

        // El cruce usa el reloj del receptor: así la espera del protocolo se mide contra la hora de llegada.
        var crossStore = new CrossStore(factory, receiver.Clock);
        _cross = new CrossWorker(crossStore, new CrossOptions(), receiver.Clock, NullLogger<CrossWorker>.Instance);

        // Las acciones del operador (H9), como las va a llamar la API (H10).
        var editStore = new EditStore(factory, receiver.Clock);
        Values = new ResultValueEditor(editStore);
        Reviews = new ReviewActions(editStore, Values);
        Assignments = new AssignmentActions(crossStore, editStore);
        Protocols = new ProtocolActions(crossStore, editStore);
    }

    public ResultValueEditor Values { get; }

    public ReviewActions Reviews { get; }

    public AssignmentActions Assignments { get; }

    public ProtocolActions Protocols { get; }

    public FixedTimeProvider Clock => _receiver.Clock;

    /// <summary>Donde quedan los archivos del diario del equipo, uno por día (H12).</summary>
    public string JournalDeviceFolder => MessageJournal.GetDeviceFolder(_receiver.Options.ResolveJournalFolder(), Bs200eTcpReceiver.DeviceName);

    public string PdfCopyFolder { get; }

    public static async Task<PipelineTestHost> StartAsync()
    {
        await TestDatabase.EmptyTablesAsync(DatabaseSetUp.Connections);
        string root = Path.Combine(Path.GetTempPath(), "lab-middleware-tests", Guid.NewGuid().ToString("N"));
        return new PipelineTestHost(ReceiverTestHost.Start(), root);
    }

    /// <summary>Como el equipo: manda los mensajes, espera los ACK, y la ingesta los lleva a la base.</summary>
    public async Task SendAsync(byte[] data, int expectedAcks)
    {
        await _receiver.SendAndCloseAsync(data, expectedAcks);
        bool saved = await _ingestion.ProcessPendingAsync(CancellationToken.None);
        Assert.That(saved, Is.True, "La ingesta falló.");
    }

    /// <summary>Manda cada mensaje por separado, todos con ACK.</summary>
    public Task SendMessagesAsync(IReadOnlyList<byte[]> messages)
    {
        byte[] data = [.. messages.SelectMany(message => message)];
        return SendAsync(data, messages.Count);
    }

    /// <summary>Deja el PDF del protocolo en la carpeta compartida y lo toma el sondeo (dos vueltas, D17).</summary>
    public async Task DropPdfAsync(MockProtocol protocol)
    {
        await DropPdfAsync($"P {protocol.Number}.pdf", MockProtocolPdf.Render(protocol));
    }

    public async Task DropPdfAsync(string fileName, byte[] content)
    {
        await File.WriteAllBytesAsync(Path.Combine(_sharedFolder, fileName), content);
        await _pdfPoller.ProcessPendingAsync(CancellationToken.None);
        await _pdfPoller.ProcessPendingAsync(CancellationToken.None);
    }

    /// <summary>
    /// Una vuelta del cruce. Después adelanta el reloj un segundo: así lo que pase después queda más nuevo (por ejemplo,
    /// un protocolo que llega después de que se abrió un caso).
    /// </summary>
    public async Task CrossAsync()
    {
        bool succeeded = await _cross.ProcessPendingAsync(CancellationToken.None);
        Assert.That(succeeded, Is.True, "La vuelta del cruce falló.");
        Clock.Advance(TimeSpan.FromSeconds(1));
    }

    public async Task<List<DeterminationView>> DeterminationsAsync(string protocolNumber)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        Protocol protocol = await db.Protocols.Include(p => p.Determinations).SingleAsync(p => p.Number == protocolNumber);

        var views = new List<DeterminationView>();
        foreach (ProtocolDetermination determination in protocol.Determinations.OrderBy(d => d.ItemOrder))
        {
            int assigned = await db.ResultAssignments.CountAsync(a => a.ProtocolDeterminationId == determination.Id && a.IsCurrent);
            views.Add(new DeterminationView(determination.PracticeCode, determination.PanelItem, determination.State, assigned));
        }

        return views;
    }

    public async Task<List<ReviewCase>> OpenCasesAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.ReviewCases.Where(c => c.Status == ReviewCaseStatus.Open).OrderBy(c => c.Id).ToListAsync();
    }

    public async Task<int> CurrentAssignmentCountAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.ResultAssignments.CountAsync(a => a.IsCurrent);
    }

    /// <summary>Activa o desactiva una variante en la base de prueba, como lo hará la web (H10).</summary>
    public static async Task SetTestActiveAsync(string testCode, bool isActive)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        await db.TestMappings.Where(m => m.TestCode == testCode).ExecuteUpdateAsync(update => update.SetProperty(m => m.IsActive, isActive));
    }

    /// <summary>Una determinación del protocolo, con su versión y su elegido (H9).</summary>
    public static async Task<ProtocolDetermination> DeterminationAsync(string protocolNumber, string practiceCode, string? panelItem = null)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.ProtocolDeterminations
            .Where(d => d.PracticeCode == practiceCode && d.PanelItem == panelItem)
            .Where(d => db.Protocols.Any(p => p.Id == d.ProtocolId && p.Number == protocolNumber))
            .SingleAsync();
    }

    /// <summary>El valor recibido de un resultado, para verificar que ninguna edición lo cambió.</summary>
    public static async Task<decimal?> ReceivedValueAsync(long resultId)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.ReceivedResults.Where(r => r.Id == resultId).Select(r => r.ValueDecimal).SingleAsync();
    }

    /// <summary>Las acciones auditadas, en orden.</summary>
    public static async Task<List<string>> AuditActionsAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.AuditEvents.OrderBy(e => e.Id).Select(e => e.Action).ToListAsync();
    }

    /// <summary>El protocolo con ese número vigente, con su versión.</summary>
    public static async Task<Protocol> ProtocolAsync(string number)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.Protocols.SingleAsync(p => p.Number == number);
    }

    /// <summary>La asignación vigente del resultado, o null.</summary>
    public static async Task<ResultAssignment?> CurrentAssignmentAsync(long resultId)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.ResultAssignments.SingleOrDefaultAsync(a => a.ReceivedResultId == resultId && a.IsCurrent);
    }

    /// <summary>La muestra del equipo en la que quedó el resultado.</summary>
    public static async Task<long> SampleIdOfAsync(long resultId)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.SampleResults.Where(link => link.ReceivedResultId == resultId).Select(link => link.DeviceSampleId).SingleAsync();
    }

    /// <summary>Un caso por id, con su estado y su versión.</summary>
    public static async Task<ReviewCase> CaseAsync(long caseId)
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.ReviewCases.SingleAsync(c => c.Id == caseId);
    }

    /// <summary>Un resumen (md5) de todas las filas de la capa inmutable: si una edición la tocara, cambiaría.</summary>
    public static async Task<string> ImmutableLayerHashAsync()
    {
        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.Owner);
        return await db.Database
            .SqlQueryRaw<string>(
                "SELECT md5(coalesce((SELECT string_agg(m::text, '|' ORDER BY m.id) FROM raw_message m), '')"
                + " || coalesce((SELECT string_agg(r::text, '|' ORDER BY r.id) FROM received_result r), '')) AS \"Value\"")
            .SingleAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _receiver.DisposeAsync();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
