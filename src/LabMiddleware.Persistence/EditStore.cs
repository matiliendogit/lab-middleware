using System.Text.Json;
using LabMiddleware.Application.Editing;
using LabMiddleware.Application.Orders;
using LabMiddleware.Domain.Catalog;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Editing;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LabMiddleware.Persistence;

/// <summary>
/// El acceso a datos de las acciones del operador (H9). Nunca escribe en la capa inmutable: el rol <c>lab_app</c> no
/// podría aunque lo intentara (doc 03 §1).
/// </summary>
public sealed class EditStore(IDbContextFactory<LabDbContext> contextFactory, TimeProvider timeProvider) : IEditStore
{
    private static readonly JsonSerializerOptions AuditJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<EditableResult>> GetResultsAsync(IReadOnlyList<long> resultIds, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        List<ReceivedResult> results = await db.ReceivedResults
            .Where(r => resultIds.Contains(r.Id))
            .OrderBy(r => r.Id)
            .ToListAsync(cancellationToken);

        List<ResultValueVersion> versions = await db.ResultValueVersions
            .Where(v => resultIds.Contains(v.ReceivedResultId))
            .OrderBy(v => v.VersionNumber)
            .ToListAsync(cancellationToken);

        var assignments = await (
            from assignment in db.ResultAssignments
            join determination in db.ProtocolDeterminations on assignment.ProtocolDeterminationId equals determination.Id
            where assignment.IsCurrent && resultIds.Contains(assignment.ReceivedResultId)
            select new { AssignmentId = assignment.Id, assignment.ReceivedResultId, DeterminationId = determination.Id, determination.ProtocolId, determination.PracticeCode, determination.PanelItem })
            .ToListAsync(cancellationToken);

        var editable = new List<EditableResult>();
        foreach (ReceivedResult result in results)
        {
            // La vigente es la de número más alto: las versiones están ordenadas.
            ResultValueVersion? latest = versions.LastOrDefault(v => v.ReceivedResultId == result.Id);
            var assignment = assignments.SingleOrDefault(a => a.ReceivedResultId == result.Id);
            AssignedTo? assignedTo = assignment is null
                ? null
                : new AssignedTo(assignment.AssignmentId, assignment.DeterminationId, assignment.ProtocolId, new DeterminationKey(assignment.PracticeCode, assignment.PanelItem));

            editable.Add(new EditableResult(
                result.Id,
                result.TestCode,
                result.ValueDecimal,
                result.ValueText,
                result.AutomaticDilution,
                result.DilutionText,
                result.ProposedDilutionFactor,
                latest?.VersionNumber ?? 0,
                latest is null ? ResultValueState.Original : StateOf(latest),
                assignedTo));
        }

        return editable;
    }

    public async Task<DeterminationForReview?> GetDeterminationAsync(long determinationId, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        ProtocolDetermination? determination = await db.ProtocolDeterminations.AsNoTracking()
            .SingleOrDefaultAsync(d => d.Id == determinationId, cancellationToken);
        if (determination is null)
        {
            return null;
        }

        List<long> resultIds = await db.ResultAssignments
            .Where(a => a.ProtocolDeterminationId == determinationId && a.IsCurrent)
            .Select(a => a.ReceivedResultId)
            .ToListAsync(cancellationToken);

        IReadOnlyList<EditableResult> results = await GetResultsAsync(resultIds, cancellationToken);
        IReadOnlyList<CaseInfo> openCases = await GetOpenDeterminationCasesAsync([determinationId], cancellationToken);
        return new DeterminationForReview(determination.Id, determination.Version, determination.ChosenResultId, results, openCases);
    }

    public async Task<CaseInfo?> GetCaseAsync(long caseId, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        ReviewCase? reviewCase = await db.ReviewCases.AsNoTracking().SingleOrDefaultAsync(c => c.Id == caseId, cancellationToken);
        return reviewCase is null ? null : ToCaseInfo(reviewCase);
    }

    public async Task<IReadOnlyList<CaseInfo>> GetOpenDeterminationCasesAsync(IReadOnlyList<long> determinationIds, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        List<ReviewCase> cases = await db.ReviewCases.AsNoTracking()
            .Where(c => c.Status == ReviewCaseStatus.Open && c.ProtocolDeterminationId != null && determinationIds.Contains(c.ProtocolDeterminationId.Value))
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);

        return cases.Select(ToCaseInfo).ToList();
    }

    public async Task<IReadOnlyList<AssignedCalculatedResult>> GetAssignedCalculatedResultsAsync(IReadOnlyList<long> protocolIds, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await (
            from assignment in db.ResultAssignments
            join determination in db.ProtocolDeterminations on assignment.ProtocolDeterminationId equals determination.Id
            join result in db.ReceivedResults on assignment.ReceivedResultId equals result.Id
            join mapping in db.TestMappings on new { result.DeviceId, result.TestCode } equals new { mapping.DeviceId, mapping.TestCode }
            where assignment.IsCurrent && protocolIds.Contains(determination.ProtocolId) && mapping.Kind == TestKind.CalculatedByDevice
            orderby determination.Id
            select new AssignedCalculatedResult(determination.Id, determination.ProtocolId, result.TestCode, result.TestName))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CaseInfo>> GetOpenResultCasesAsync(IReadOnlyList<long> resultIds, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        List<ReviewCase> cases = await db.ReviewCases.AsNoTracking()
            .Where(c => c.Status == ReviewCaseStatus.Open && c.ReceivedResultId != null && resultIds.Contains(c.ReceivedResultId.Value))
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);

        return cases.Select(ToCaseInfo).ToList();
    }

    public async Task<SampleInfo?> GetSampleAsync(long sampleId, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        bool exists = await db.DeviceSamples.AnyAsync(s => s.Id == sampleId, cancellationToken);
        if (!exists)
        {
            return null;
        }

        List<long> resultIds = await db.SampleResults
            .Where(link => link.DeviceSampleId == sampleId)
            .OrderBy(link => link.ReceivedResultId)
            .Select(link => link.ReceivedResultId)
            .ToListAsync(cancellationToken);

        List<ReviewCase> openCases = await db.ReviewCases.AsNoTracking()
            .Where(c => c.Status == ReviewCaseStatus.Open && c.DeviceSampleId == sampleId)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);

        return new SampleInfo(sampleId, resultIds, openCases.Select(ToCaseInfo).ToList());
    }

    public async Task<ProtocolInfo?> GetProtocolAsync(long protocolId, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        Protocol? protocol = await db.Protocols.AsNoTracking().SingleOrDefaultAsync(p => p.Id == protocolId, cancellationToken);
        if (protocol is null)
        {
            return null;
        }

        List<ProtocolAssignment> assignments = await (
            from assignment in db.ResultAssignments
            join determination in db.ProtocolDeterminations on assignment.ProtocolDeterminationId equals determination.Id
            join result in db.ReceivedResults on assignment.ReceivedResultId equals result.Id
            where assignment.IsCurrent && determination.ProtocolId == protocolId
            orderby assignment.Id
            select new ProtocolAssignment(
                assignment.Id, result.Id, determination.Id, assignment.Origin == AssignmentOrigin.Automatic, result.ProtocolCandidates))
            .ToListAsync(cancellationToken);

        OrderPatient patient = ProtocolOrderJson.DeserializePatient(protocol.PatientJson);
        return new ProtocolInfo(protocol.Id, protocol.Number, protocol.Version, patient, assignments);
    }

    public async Task<bool> ProtocolNumberExistsAsync(string number, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Protocols.AnyAsync(p => p.Number == number, cancellationToken);
    }

    public async Task<IReadOnlyList<ValueVersionView>> GetValueHistoryAsync(long resultId, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        List<ResultValueVersion> versions = await db.ResultValueVersions
            .Where(v => v.ReceivedResultId == resultId)
            .OrderBy(v => v.VersionNumber)
            .ToListAsync(cancellationToken);

        var history = new List<ValueVersionView>();
        foreach (ResultValueVersion version in versions)
        {
            history.Add(new ValueVersionView(
                version.VersionNumber,
                Enum.Parse<EditReason>(version.Reason),
                StateOf(version),
                version.DisplayedValue,
                version.Note,
                version.Operator,
                version.CreatedAt));
        }

        return history;
    }

    public async Task<bool> SaveAsync(EditChanges changes, OperatorContext who, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();

        try
        {
            bool versionsAreCurrent = await AddValueVersionsAsync(db, changes.ValueVersions, who, now, cancellationToken);
            if (!versionsAreCurrent)
            {
                return false;
            }

            await SetChosenResultsAsync(db, changes.ChosenResults, cancellationToken);

            bool casesAreOpen = await CloseCasesAsync(db, changes.CasesToClose, who, now, cancellationToken);
            if (!casesAreOpen)
            {
                return false;
            }

            bool assignmentsAreCurrent = await EndAssignmentsAsync(db, changes.AssignmentsToEnd, cancellationToken);
            if (!assignmentsAreCurrent)
            {
                return false;
            }

            await EditProtocolAsync(db, changes.ProtocolEdit, now, cancellationToken);

            // Acá la base controla las versiones (xmin) y los índices únicos. Las asignaciones que terminan se guardan
            // antes de agregar las nuevas: una sola vigente por resultado.
            await db.SaveChangesAsync(cancellationToken);

            AddManualAssignments(db, changes.NewAssignments, now);
            await AddManualProtocolAsync(db, changes.NewProtocol, who, now, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            foreach (var reviewCase in changes.CasesToOpen)
            {
                await ReviewCaseWriter.AddIfNotOpenAsync(db, reviewCase, now, cancellationToken);
            }

            foreach (DeterminationCaseToOpen determinationCase in changes.DeterminationCasesToOpen)
            {
                await ReviewCaseWriter.OpenOrUpdateDeterminationCaseAsync(db, determinationCase.DeterminationId, determinationCase.Case, now, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);

            foreach (long determinationId in changes.DeterminationsToRefresh)
            {
                await RefreshDeterminationAsync(db, determinationId, now, cancellationToken);
            }

            AddAuditEvents(db, changes.AuditEntries, who, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // Otro puesto cambió la determinación o el caso desde que lo vio este operador.
            return false;
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // Otro puesto guardó la misma versión del valor al mismo tiempo (escenario 11).
            return false;
        }
    }

    /// <summary>
    /// Agrega las versiones nuevas. Devuelve false si la vigente ya no es la que vio el operador. Si dos puestos
    /// pasan este control a la vez, el índice único rechaza al segundo al guardar.
    /// </summary>
    private static async Task<bool> AddValueVersionsAsync(
        LabDbContext db, List<NewValueVersion> versions, OperatorContext who, DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (NewValueVersion version in versions)
        {
            int current = await db.ResultValueVersions
                .Where(v => v.ReceivedResultId == version.ResultId)
                .MaxAsync(v => (int?)v.VersionNumber, cancellationToken) ?? 0;
            if (current != version.PreviousVersion)
            {
                return false;
            }

            db.ResultValueVersions.Add(new ResultValueVersion
            {
                ReceivedResultId = version.ResultId,
                VersionNumber = version.PreviousVersion + 1,
                Reason = version.Reason.ToString(),
                DilutionFactor = version.State.DilutionFactor,
                ManualValueText = version.State.ManualValueText,
                ManualValue = version.State.ManualValue,
                DisplayedValue = version.DisplayedValue,
                IsDoubtful = version.State.IsDoubtful,
                Note = version.Note,
                Operator = who.Operator,
                Workstation = who.Workstation,
                CreatedAt = now,
            });
        }

        return true;
    }

    private static async Task SetChosenResultsAsync(LabDbContext db, List<ChosenResult> choices, CancellationToken cancellationToken)
    {
        foreach (ChosenResult choice in choices)
        {
            ProtocolDetermination determination = await db.ProtocolDeterminations.SingleAsync(d => d.Id == choice.DeterminationId, cancellationToken);

            // El UPDATE va a exigir la versión que vio el operador, no la que se acaba de leer.
            db.Entry(determination).Property(d => d.Version).OriginalValue = choice.ExpectedVersion;
            determination.ChosenResultId = choice.ResultId;
        }
    }

    /// <summary>Cierra los casos como resueltos. Devuelve false si alguno ya no estaba abierto.</summary>
    private static async Task<bool> CloseCasesAsync(
        LabDbContext db, List<CaseToClose> casesToClose, OperatorContext who, DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (CaseToClose toClose in casesToClose)
        {
            ReviewCase reviewCase = await db.ReviewCases.SingleAsync(c => c.Id == toClose.CaseId, cancellationToken);
            if (reviewCase.Status != ReviewCaseStatus.Open)
            {
                return false;
            }

            if (toClose.ExpectedVersion is not null)
            {
                db.Entry(reviewCase).Property(c => c.Version).OriginalValue = toClose.ExpectedVersion.Value;
            }

            reviewCase.Status = toClose.IsDiscarded ? ReviewCaseStatus.Discarded : ReviewCaseStatus.Resolved;
            reviewCase.Resolution = toClose.Resolution;
            reviewCase.ClosedAt = now;
            reviewCase.ClosedBy = ReviewCaseWriter.ByOperator;
            reviewCase.Operator = who.Operator;
        }

        return true;
    }

    /// <summary>Las asignaciones dejan de estar vigentes. Devuelve false si alguna ya no lo estaba.</summary>
    private static async Task<bool> EndAssignmentsAsync(LabDbContext db, List<long> assignmentIds, CancellationToken cancellationToken)
    {
        foreach (long assignmentId in assignmentIds)
        {
            ResultAssignment assignment = await db.ResultAssignments.SingleAsync(a => a.Id == assignmentId, cancellationToken);
            if (!assignment.IsCurrent)
            {
                return false;
            }

            assignment.IsCurrent = false;
        }

        return true;
    }

    private static void AddManualAssignments(LabDbContext db, List<NewManualAssignment> assignments, DateTimeOffset now)
    {
        foreach (NewManualAssignment assignment in assignments)
        {
            db.ResultAssignments.Add(new ResultAssignment
            {
                ReceivedResultId = assignment.ResultId,
                ProtocolDeterminationId = assignment.DeterminationId,
                Origin = AssignmentOrigin.Manual,
                Rule = assignment.Rule,
                IsCurrent = true,
                CreatedAt = now,
            });
        }
    }

    /// <summary>
    /// Escenario 10: el número vigente cambia y el original queda. <see cref="Protocol.NumberSetAt"/> hace que el cruce
    /// vuelva a evaluar los "protocolo no encontrado" de los resultados que traen el número nuevo.
    /// </summary>
    private static async Task EditProtocolAsync(LabDbContext db, ProtocolEdit? edit, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (edit is null)
        {
            return;
        }

        Protocol protocol = await db.Protocols.SingleAsync(p => p.Id == edit.ProtocolId, cancellationToken);
        db.Entry(protocol).Property(p => p.Version).OriginalValue = edit.ExpectedVersion;

        if (edit.NewNumber is not null)
        {
            protocol.Number = edit.NewNumber;
            protocol.NumberSetAt = now;
        }

        if (edit.NewPatient is not null)
        {
            protocol.PatientJson = ProtocolOrderJson.SerializePatient(edit.NewPatient);
        }
    }

    /// <summary>Crea el protocolo manual con sus determinaciones, sus casos y su evento de auditoría.</summary>
    private static async Task AddManualProtocolAsync(
        LabDbContext db, NewManualProtocol? newProtocol, OperatorContext who, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (newProtocol is null)
        {
            return;
        }

        var protocol = new Protocol
        {
            Number = newProtocol.Number,
            OriginalNumber = newProtocol.Number,
            NumberSetAt = now,
            Origin = ProtocolOrigin.Manual,
            Date = newProtocol.Date,
            TimeText = "",
            PatientJson = ProtocolOrderJson.SerializePatient(newProtocol.Patient),
            FreeTextLines = [],
            CreatedAt = now,
        };

        foreach (ExpandedDetermination determination in newProtocol.Determinations)
        {
            protocol.Determinations.Add(new ProtocolDetermination
            {
                PracticeCode = determination.PracticeCode,
                PracticeName = determination.PracticeName,
                PanelItem = determination.PanelItem,
                ItemOrder = determination.Order,
                State = determination.State,
            });
        }

        db.Protocols.Add(protocol);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var reviewCase in newProtocol.CasesToOpen)
        {
            await ReviewCaseWriter.AddIfNotOpenAsync(db, reviewCase with { ProtocolId = protocol.Id }, now, cancellationToken);
        }

        // El original de un protocolo manual queda en este evento.
        var created = new { newProtocol.Number, newProtocol.Date, newProtocol.Patient, Determinations = newProtocol.Determinations.Count };
        db.AuditEvents.Add(NewAuditEvent(new AuditEntry("CreateManualProtocol", "Protocol", protocol.Id, null, created), who, now));
    }

    /// <summary>
    /// Recalcula el estado con <see cref="DeterminationStatus"/>. Antes deja los datos coherentes: el elegido tiene
    /// que estar vigente, y un duplicado con menos de dos resultados ya no tiene sentido.
    /// </summary>
    private static async Task RefreshDeterminationAsync(LabDbContext db, long determinationId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ProtocolDetermination determination = await db.ProtocolDeterminations.SingleAsync(d => d.Id == determinationId, cancellationToken);
        bool isDoneByThisDevice = determination.State != DeterminationState.NotDoneByThisDevice
            && determination.State != DeterminationState.UnknownPractice;
        if (!isDoneByThisDevice)
        {
            return;
        }

        List<long> currentResultIds = await db.ResultAssignments
            .Where(a => a.ProtocolDeterminationId == determinationId && a.IsCurrent)
            .Select(a => a.ReceivedResultId)
            .ToListAsync(cancellationToken);

        if (determination.ChosenResultId is not null && !currentResultIds.Contains(determination.ChosenResultId.Value))
        {
            determination.ChosenResultId = null;
        }

        // Sin resultados, ningún caso de la determinación tiene sentido; con uno, el duplicado tampoco.
        if (currentResultIds.Count == 0)
        {
            await SupersedeOpenCasesAsync(db, determinationId, onlyType: null, now, cancellationToken);
        }
        else if (currentResultIds.Count < 2)
        {
            await SupersedeOpenCasesAsync(db, determinationId, ReviewCaseType.Duplicate.ToString(), now, cancellationToken);
        }

        bool hasOpenCase = await db.ReviewCases.AnyAsync(
            c => c.ProtocolDeterminationId == determinationId && c.Status == ReviewCaseStatus.Open, cancellationToken);
        determination.State = DeterminationStatus.Decide(currentResultIds.Count, determination.ChosenResultId is not null, hasOpenCase);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <param name="onlyType">Solo los casos de ese tipo; null para todos los de la determinación.</param>
    private static async Task SupersedeOpenCasesAsync(LabDbContext db, long determinationId, string? onlyType, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await db.ReviewCases
            .Where(c => c.ProtocolDeterminationId == determinationId && c.Status == ReviewCaseStatus.Open)
            .Where(c => onlyType == null || c.Type == onlyType)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(c => c.Status, ReviewCaseStatus.Superseded)
                    .SetProperty(c => c.ClosedAt, now)
                    .SetProperty(c => c.ClosedBy, ReviewCaseWriter.BySystem),
                cancellationToken);
    }

    private static void AddAuditEvents(LabDbContext db, List<AuditEntry> entries, OperatorContext who, DateTimeOffset now)
    {
        foreach (AuditEntry entry in entries)
        {
            db.AuditEvents.Add(NewAuditEvent(entry, who, now));
        }
    }

    private static AuditEvent NewAuditEvent(AuditEntry entry, OperatorContext who, DateTimeOffset now)
    {
        return new AuditEvent
        {
            OccurredAt = now,
            Action = entry.Action,
            EntityType = entry.EntityType,
            EntityId = entry.EntityId,
            BeforeJson = ToJson(entry.Before),
            AfterJson = ToJson(entry.After),
            Origin = ReviewCaseWriter.ByOperator,
            Operator = who.Operator,
            Workstation = who.Workstation,
        };
    }

    private static string? ToJson(object? value)
    {
        return value is null ? null : JsonSerializer.Serialize(value, value.GetType(), AuditJsonOptions);
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
    }

    private static ResultValueState StateOf(ResultValueVersion version)
    {
        return new ResultValueState(version.DilutionFactor, version.ManualValueText, version.ManualValue, version.IsDoubtful);
    }

    private static CaseInfo ToCaseInfo(ReviewCase reviewCase)
    {
        return new CaseInfo(
            reviewCase.Id,
            Enum.Parse<ReviewCaseType>(reviewCase.Type),
            reviewCase.Status == ReviewCaseStatus.Open,
            reviewCase.Version,
            reviewCase.ProtocolDeterminationId,
            ReviewCaseWriter.ProposalOf(reviewCase.ProposalJson));
    }
}
