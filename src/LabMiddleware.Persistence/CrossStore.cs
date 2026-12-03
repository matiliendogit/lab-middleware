using LabMiddleware.Application.Cross;
using LabMiddleware.Application.Orders;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>
/// El acceso a datos del cruce (doc 06). Cada operación abre su propio contexto, y las que escriben varias cosas lo
/// hacen en una sola transacción: o queda todo o no queda nada.
/// </summary>
public sealed class CrossStore(IDbContextFactory<LabDbContext> contextFactory, TimeProvider timeProvider) : ICrossStore
{
    // Hoy hay un solo equipo (doc 02 §7). Con otro, el cruce va a necesitar el mapeo de cada uno.
    private const string DeviceName = "BS-200E";

    private const string OpenedBySystem = "System";

    public Task<Catalogs> LoadCatalogsAsync(CancellationToken cancellationToken)
    {
        return new CatalogReader(contextFactory).LoadAsync(DeviceName, cancellationToken);
    }

    public async Task<IReadOnlyList<PdfToProcess>> GetUnprocessedPdfsAsync(CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        string rejectedCaseType = ReviewCaseType.PdfRejected.ToString();

        // Procesado = ya tiene protocolo, o ya tiene su caso de rechazo (abierto o cerrado).
        List<PdfDocument> documents = await db.PdfDocuments
            .Where(d => !db.ProtocolDocuments.Any(pd => pd.PdfDocumentId == d.Id))
            .Where(d => !db.ReviewCases.Any(c => c.PdfDocumentId == d.Id && c.Type == rejectedCaseType))
            .OrderBy(d => d.Id)
            .ToListAsync(cancellationToken);

        var pdfs = new List<PdfToProcess>();
        foreach (PdfDocument document in documents)
        {
            ProtocolOrder? order = document.OrderJson is null ? null : ProtocolOrderJson.Deserialize(document.OrderJson);
            pdfs.Add(new PdfToProcess(document.Id, document.Status, order, document.RejectionReasons));
        }

        return pdfs;
    }

    public async Task<ExistingProtocol?> FindProtocolAsync(string protocolNumber, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        Protocol? protocol = await db.Protocols.SingleOrDefaultAsync(p => p.Number == protocolNumber, cancellationToken);
        if (protocol is null)
        {
            return null;
        }

        // El pedido original es el del PDF que creó el protocolo.
        string sourceOrderJson = await db.ProtocolDocuments
            .Where(pd => pd.ProtocolId == protocol.Id && pd.Relation == ProtocolDocumentRelation.Created)
            .Join(db.PdfDocuments, pd => pd.PdfDocumentId, d => d.Id, (pd, d) => d.OrderJson!)
            .SingleAsync(cancellationToken);

        return new ExistingProtocol(protocol.Id, ProtocolOrderJson.Deserialize(sourceOrderJson));
    }

    public async Task CreateProtocolAsync(NewProtocol protocol, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();

        Protocol entity = ToEntity(protocol, now);
        db.Protocols.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        db.ProtocolDocuments.Add(NewProtocolDocument(protocol.SourcePdfDocumentId, entity.Id, ProtocolDocumentRelation.Created, now));
        foreach (NewReviewCase reviewCase in protocol.CasesToOpen)
        {
            await AddCaseIfNotOpenAsync(db, reviewCase with { ProtocolId = entity.Id }, now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RegisterReprintAsync(
        long pdfDocumentId, long protocolId, ProtocolDocumentRelation relation, NewReviewCase? caseToOpen, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();

        db.ProtocolDocuments.Add(NewProtocolDocument(pdfDocumentId, protocolId, relation, now));
        if (caseToOpen is not null)
        {
            await AddCaseIfNotOpenAsync(db, caseToOpen, now, cancellationToken);
        }

        // Una sola llamada a SaveChanges: la relación y el caso quedan juntos.
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task OpenCaseAsync(NewReviewCase reviewCase, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await AddCaseIfNotOpenAsync(db, reviewCase, timeProvider.GetUtcNow(), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Agrega el caso al contexto, salvo que ya haya uno abierto con la misma clave.</summary>
    private static async Task AddCaseIfNotOpenAsync(LabDbContext db, NewReviewCase reviewCase, DateTimeOffset now, CancellationToken cancellationToken)
    {
        string subjectKey = SubjectKeyOf(reviewCase);
        bool alreadyOpen = await db.ReviewCases.AnyAsync(c => c.SubjectKey == subjectKey && c.Status == ReviewCaseStatus.Open, cancellationToken);
        if (alreadyOpen)
        {
            return;
        }

        db.ReviewCases.Add(new ReviewCase
        {
            Type = reviewCase.Type.ToString(),
            Reason = reviewCase.Reason,
            SubjectKey = subjectKey,
            ProtocolId = reviewCase.ProtocolId,
            PdfDocumentId = reviewCase.PdfDocumentId,
            Status = ReviewCaseStatus.Open,
            OpenedBy = OpenedBySystem,
            CreatedAt = now,
        });
    }

    /// <summary>Tipo y referencias en un texto, por ejemplo "PdfRejected:protocol=-:pdf=12".</summary>
    private static string SubjectKeyOf(NewReviewCase reviewCase)
    {
        string protocol = reviewCase.ProtocolId?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-";
        string pdf = reviewCase.PdfDocumentId?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-";
        return $"{reviewCase.Type}:protocol={protocol}:pdf={pdf}";
    }

    private static Protocol ToEntity(NewProtocol protocol, DateTimeOffset now)
    {
        ProtocolOrder order = protocol.Order;
        var entity = new Protocol
        {
            Number = order.ProtocolNumber,
            Date = order.Date,
            TimeText = order.TimeText,
            PatientJson = ProtocolOrderJson.SerializePatient(order.Patient),
            FreeTextLines = [.. order.FreeTextLines],
            CreatedAt = now,
        };

        foreach (ExpandedDetermination determination in protocol.Determinations)
        {
            entity.Determinations.Add(new ProtocolDetermination
            {
                PracticeCode = determination.PracticeCode,
                PracticeName = determination.PracticeName,
                PanelItem = determination.PanelItem,
                ItemOrder = determination.Order,
                State = determination.State,
            });
        }

        return entity;
    }

    private static ProtocolDocument NewProtocolDocument(long pdfDocumentId, long protocolId, ProtocolDocumentRelation relation, DateTimeOffset now)
    {
        return new ProtocolDocument
        {
            PdfDocumentId = pdfDocumentId,
            ProtocolId = protocolId,
            Relation = relation,
            CreatedAt = now,
        };
    }
}
