using System.Globalization;
using System.Text.Json;
using LabMiddleware.Application.Cross;
using LabMiddleware.Application.Ingestion;
using LabMiddleware.Application.Orders;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Domain.Samples;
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

    private static readonly JsonSerializerOptions ProposalJsonOptions = new(JsonSerializerDefaults.Web);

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

    // ---- Mensajes y muestras (H8b) ----

    public async Task<IReadOnlyList<long>> GetUninterpretedMessagesWithoutCaseAsync(CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        string caseType = ReviewCaseType.UninterpretableMessage.ToString();

        return await db.RawMessages
            .Where(m => m.ParseStatus == ParseStatus.Error)
            .Where(m => !db.ReviewCases.Any(c => c.RawMessageId == m.Id && c.Type == caseType))
            .OrderBy(m => m.Id)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UngroupedResult>> GetUngroupedResultsAsync(CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        List<ReceivedResult> results = await db.ReceivedResults
            .Where(r => !db.SampleResults.Any(s => s.ReceivedResultId == r.Id))
            .OrderBy(r => r.Id)
            .ToListAsync(cancellationToken);

        var ungrouped = new List<UngroupedResult>();
        foreach (ReceivedResult result in results)
        {
            var sample = new SampleKey(result.DeviceId, result.SampleNumber, result.SampleTimeText, result.SampleIdentificationText);
            ungrouped.Add(new UngroupedResult(result.Id, sample, ToIdentificationIssues(result.SampleIdentificationIssues)));
        }

        return ungrouped;
    }

    public async Task<long?> FindSampleAsync(SampleKey sample, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await db.DeviceSamples
            .Where(s => s.DeviceId == sample.DeviceId
                && s.SampleNumber == sample.SampleNumber
                && s.SampleTimeText == sample.SampleTimeText
                && s.IdentificationText == sample.IdentificationText)
            .Select(s => (long?)s.Id)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SampleKey>> GetSamplesWithNumberAsync(int deviceId, string sampleNumber, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await db.DeviceSamples
            .Where(s => s.DeviceId == deviceId && s.SampleNumber == sampleNumber)
            .Select(s => new SampleKey(s.DeviceId, s.SampleNumber, s.SampleTimeText, s.IdentificationText))
            .ToListAsync(cancellationToken);
    }

    public async Task<long> CreateSampleAsync(SampleKey sample, IReadOnlyList<NewReviewCase> casesToOpen, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();

        var entity = new DeviceSample
        {
            DeviceId = sample.DeviceId,
            SampleNumber = sample.SampleNumber,
            SampleTimeText = sample.SampleTimeText,
            IdentificationText = sample.IdentificationText,
            CreatedAt = now,
        };
        db.DeviceSamples.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        foreach (NewReviewCase reviewCase in casesToOpen)
        {
            await AddCaseIfNotOpenAsync(db, reviewCase with { DeviceSampleId = entity.Id }, now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return entity.Id;
    }

    public async Task LinkResultToSampleAsync(long resultId, long sampleId, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        bool alreadyLinked = await db.SampleResults.AnyAsync(s => s.ReceivedResultId == resultId, cancellationToken);
        if (alreadyLinked)
        {
            return;
        }

        db.SampleResults.Add(new SampleResult { ReceivedResultId = resultId, DeviceSampleId = sampleId });
        await db.SaveChangesAsync(cancellationToken);
    }

    // ---- Cruce de resultados (H8b) ----

    public async Task SupersedeCasesWithNewProtocolsAsync(CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        string[] waitingTypes = [ReviewCaseType.ProtocolNotFound.ToString(), ReviewCaseType.SeveralProtocols.ToString()];
        DateTimeOffset now = timeProvider.GetUtcNow();

        // Solo los que abrió el sistema: lo que ya tocó un operador no se cambia.
        await db.ReviewCases
            .Where(c => c.Status == ReviewCaseStatus.Open && c.OpenedBy == OpenedBySystem && waitingTypes.Contains(c.Type))
            .Where(c => db.ReceivedResults.Any(r => r.Id == c.ReceivedResultId
                && db.Protocols.Any(p => r.ProtocolCandidates.Contains(p.Number) && p.CreatedAt > c.CreatedAt)))
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(c => c.Status, ReviewCaseStatus.Superseded)
                    .SetProperty(c => c.ClosedAt, now),
                cancellationToken);
    }

    public async Task<IReadOnlyList<ResultToCross>> GetPendingResultsAsync(CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var rows = await (
            from result in db.ReceivedResults
            join link in db.SampleResults on result.Id equals link.ReceivedResultId
            join message in db.RawMessages on result.RawMessageId equals message.Id
            where !db.ResultAssignments.Any(a => a.ReceivedResultId == result.Id && a.IsCurrent)
            where !db.ReviewCases.Any(c => c.Status == ReviewCaseStatus.Open
                && (c.ReceivedResultId == result.Id || c.DeviceSampleId == link.DeviceSampleId))
            orderby result.Id
            select new { Result = result, link.DeviceSampleId, MessageId = message.Id, message.ReceivedAt, message.Sha256 })
            .ToListAsync(cancellationToken);

        List<long> sampleIds = rows.Select(row => row.DeviceSampleId).Distinct().ToList();
        Dictionary<long, List<SampleValue>> valuesBySample = await ReadSampleValuesAsync(db, sampleIds, cancellationToken);

        var pending = new List<ResultToCross>();
        foreach (var row in rows)
        {
            bool isRetransmission = await IsRetransmissionAsync(db, row.MessageId, row.Sha256, row.ReceivedAt, cancellationToken);
            pending.Add(new ResultToCross(
                row.Result.Id,
                row.Result.TestCode,
                ToIdentification(row.Result),
                HasParseIssues: row.Result.ParseIssues.Length > 0,
                isRetransmission,
                row.ReceivedAt,
                row.Result.ValueDecimal,
                row.Result.Unit,
                valuesBySample.GetValueOrDefault(row.DeviceSampleId, [])));
        }

        return pending;
    }

    public async Task<IReadOnlyList<string>> GetProtocolNumbersAsync(CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Protocols.Select(p => p.Number).ToListAsync(cancellationToken);
    }

    /// <summary>Los valores de todos los resultados de esas muestras, para los criterios de las calculadas (doc 06 §6bis).</summary>
    private static async Task<Dictionary<long, List<SampleValue>>> ReadSampleValuesAsync(
        LabDbContext db, List<long> sampleIds, CancellationToken cancellationToken)
    {
        var rows = await (
            from link in db.SampleResults
            join result in db.ReceivedResults on link.ReceivedResultId equals result.Id
            where sampleIds.Contains(link.DeviceSampleId)
            orderby result.Id
            select new { link.DeviceSampleId, result.TestCode, result.ValueDecimal, result.Unit })
            .ToListAsync(cancellationToken);

        var valuesBySample = new Dictionary<long, List<SampleValue>>();
        foreach (var row in rows)
        {
            if (!valuesBySample.TryGetValue(row.DeviceSampleId, out List<SampleValue>? values))
            {
                values = [];
                valuesBySample[row.DeviceSampleId] = values;
            }

            values.Add(new SampleValue(row.TestCode, row.ValueDecimal, row.Unit));
        }

        return valuesBySample;
    }

    public async Task<IReadOnlyList<CandidateProtocol>> GetCandidateProtocolsAsync(IReadOnlyList<string> protocolNumbers, CancellationToken cancellationToken)
    {
        if (protocolNumbers.Count == 0)
        {
            return [];
        }

        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        List<Protocol> protocols = await db.Protocols
            .Include(p => p.Determinations)
            .Where(p => protocolNumbers.Contains(p.Number))
            .ToListAsync(cancellationToken);

        List<long> determinationIds = protocols.SelectMany(p => p.Determinations).Select(d => d.Id).ToList();
        var assigned = await (
            from assignment in db.ResultAssignments
            join result in db.ReceivedResults on assignment.ReceivedResultId equals result.Id
            where assignment.IsCurrent && determinationIds.Contains(assignment.ProtocolDeterminationId)
            orderby assignment.Id
            select new { assignment.ProtocolDeterminationId, assignment.ReceivedResultId, result.DilutionText, result.TestCode })
            .ToListAsync(cancellationToken);

        // En el orden del PID-5: así la propuesta muestra los protocolos como se tipearon.
        var candidates = new List<CandidateProtocol>();
        foreach (string number in protocolNumbers)
        {
            Protocol? protocol = protocols.FirstOrDefault(p => p.Number == number);
            if (protocol is null)
            {
                continue;
            }

            var determinations = new List<CandidateDetermination>();
            foreach (ProtocolDetermination determination in protocol.Determinations.OrderBy(d => d.ItemOrder))
            {
                List<AssignedResult> results = assigned
                    .Where(a => a.ProtocolDeterminationId == determination.Id)
                    .Select(a => new AssignedResult(a.ReceivedResultId, IsManualDilution: a.DilutionText is not null, a.TestCode))
                    .ToList();
                determinations.Add(new CandidateDetermination(determination.Id, determination.PracticeCode, determination.PanelItem, determination.State, results));
            }

            string patientName = ProtocolOrderJson.DeserializePatient(protocol.PatientJson).Name;
            candidates.Add(new CandidateProtocol(protocol.Id, protocol.Number, patientName, determinations));
        }

        return candidates;
    }

    public async Task AssignAsync(long resultId, AssignResult assignment, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();

        bool alreadyAssigned = await db.ResultAssignments.AnyAsync(a => a.ReceivedResultId == resultId && a.IsCurrent, cancellationToken);
        if (alreadyAssigned)
        {
            return;
        }

        db.ResultAssignments.Add(new ResultAssignment
        {
            ReceivedResultId = resultId,
            ProtocolDeterminationId = assignment.DeterminationId,
            Origin = AssignmentOrigin.Automatic,
            Rule = assignment.Rule,
            IsCurrent = true,
            CreatedAt = now,
        });

        ProtocolDetermination determination = await db.ProtocolDeterminations.SingleAsync(d => d.Id == assignment.DeterminationId, cancellationToken);
        determination.State = assignment.NewState;

        if (assignment.Case is not null)
        {
            await OpenOrUpdateDeterminationCaseAsync(db, assignment.DeterminationId, assignment.Case, now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Un caso por determinación y tipo. Si ya estaba abierto (llega un tercer resultado), se actualiza su propuesta.
    /// Un duplicado reemplaza a los otros casos abiertos de la misma determinación (dilución a confirmar, criterio de
    /// la LDL): el duplicado ya muestra todos los resultados con la preselección que corresponde (doc 06 §6.2, §6bis).
    /// </summary>
    private static async Task OpenOrUpdateDeterminationCaseAsync(
        LabDbContext db, long determinationId, DeterminationCase determinationCase, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (determinationCase.Type == ReviewCaseType.Duplicate)
        {
            string duplicateType = ReviewCaseType.Duplicate.ToString();
            await db.ReviewCases
                .Where(c => c.ProtocolDeterminationId == determinationId && c.Type != duplicateType && c.Status == ReviewCaseStatus.Open)
                .ExecuteUpdateAsync(
                    update => update
                        .SetProperty(c => c.Status, ReviewCaseStatus.Superseded)
                        .SetProperty(c => c.ClosedAt, now),
                    cancellationToken);
        }

        var reviewCase = new NewReviewCase(determinationCase.Type, determinationCase.Reason, DeterminationId: determinationId, Proposal: determinationCase.Proposal);
        string subjectKey = SubjectKeyOf(reviewCase);
        ReviewCase? open = await db.ReviewCases.SingleOrDefaultAsync(c => c.SubjectKey == subjectKey && c.Status == ReviewCaseStatus.Open, cancellationToken);
        if (open is null)
        {
            await AddCaseIfNotOpenAsync(db, reviewCase, now, cancellationToken);
            return;
        }

        open.Reason = reviewCase.Reason;
        open.ProposalJson = ProposalJsonOf(reviewCase.Proposal);
    }

    /// <summary>
    /// Doc 04 §4.4: mismos bytes que un mensaje anterior del mismo día (hora local del host) es una retransmisión
    /// probable, no una repetición de la prueba.
    /// </summary>
    private async Task<bool> IsRetransmissionAsync(
        LabDbContext db, long messageId, byte[] sha256, DateTimeOffset receivedAt, CancellationToken cancellationToken)
    {
        DateTimeOffset local = TimeZoneInfo.ConvertTime(receivedAt, timeProvider.LocalTimeZone);
        var dayStart = new DateTimeOffset(local.Date, local.Offset);
        DateTimeOffset dayStartUtc = dayStart.ToUniversalTime();
        DateTimeOffset dayEndUtc = dayStart.AddDays(1).ToUniversalTime();

        return await db.RawMessages.AnyAsync(
            m => m.Id < messageId && m.Sha256 == sha256 && m.ReceivedAt >= dayStartUtc && m.ReceivedAt < dayEndUtc,
            cancellationToken);
    }

    private static SampleIdentification ToIdentification(ReceivedResult result)
    {
        return new SampleIdentification(
            result.SampleIdentificationText,
            result.ProtocolCandidates,
            result.DilutionText,
            result.ProposedDilutionFactor,
            result.ExtraText,
            ToIdentificationIssues(result.SampleIdentificationIssues));
    }

    private static List<SampleIdentificationIssue> ToIdentificationIssues(string[] issueNames)
    {
        var issues = new List<SampleIdentificationIssue>();
        foreach (string name in issueNames)
        {
            issues.Add(Enum.Parse<SampleIdentificationIssue>(name));
        }

        return issues;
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
            ReceivedResultId = reviewCase.ReceivedResultId,
            DeviceSampleId = reviewCase.DeviceSampleId,
            RawMessageId = reviewCase.RawMessageId,
            ProtocolDeterminationId = reviewCase.DeterminationId,
            ProposalJson = ProposalJsonOf(reviewCase.Proposal),
            Status = ReviewCaseStatus.Open,
            OpenedBy = OpenedBySystem,
            CreatedAt = now,
        });
    }

    /// <summary>Tipo y referencias en un texto, por ejemplo "Duplicate:protocol=-:pdf=-:result=-:sample=-:message=-:determination=8".</summary>
    private static string SubjectKeyOf(NewReviewCase reviewCase)
    {
        return $"{reviewCase.Type}"
            + $":protocol={IdText(reviewCase.ProtocolId)}"
            + $":pdf={IdText(reviewCase.PdfDocumentId)}"
            + $":result={IdText(reviewCase.ReceivedResultId)}"
            + $":sample={IdText(reviewCase.DeviceSampleId)}"
            + $":message={IdText(reviewCase.RawMessageId)}"
            + $":determination={IdText(reviewCase.DeterminationId)}";
    }

    private static string IdText(long? id)
    {
        return id?.ToString(CultureInfo.InvariantCulture) ?? "-";
    }

    private static string? ProposalJsonOf(CaseProposal? proposal)
    {
        return proposal is null ? null : JsonSerializer.Serialize(proposal, ProposalJsonOptions);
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
