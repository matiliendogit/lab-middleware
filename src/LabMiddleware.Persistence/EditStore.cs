using System.Text.Json;
using LabMiddleware.Application.Editing;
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
            select new { assignment.ReceivedResultId, DeterminationId = determination.Id, determination.ProtocolId, determination.PracticeCode, determination.PanelItem })
            .ToListAsync(cancellationToken);

        var editable = new List<EditableResult>();
        foreach (ReceivedResult result in results)
        {
            // La vigente es la de número más alto: las versiones están ordenadas.
            ResultValueVersion? latest = versions.LastOrDefault(v => v.ReceivedResultId == result.Id);
            var assignment = assignments.SingleOrDefault(a => a.ReceivedResultId == result.Id);
            AssignedTo? assignedTo = assignment is null
                ? null
                : new AssignedTo(assignment.DeterminationId, assignment.ProtocolId, new DeterminationKey(assignment.PracticeCode, assignment.PanelItem));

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

            // Acá la base controla las versiones (xmin) y el índice único de las versiones del valor.
            await db.SaveChangesAsync(cancellationToken);

            foreach (var reviewCase in changes.CasesToOpen)
            {
                await ReviewCaseWriter.AddIfNotOpenAsync(db, reviewCase, now, cancellationToken);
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

            reviewCase.Status = ReviewCaseStatus.Resolved;
            reviewCase.Resolution = toClose.Resolution;
            reviewCase.ClosedAt = now;
            reviewCase.ClosedBy = ReviewCaseWriter.ByOperator;
            reviewCase.Operator = who.Operator;
        }

        return true;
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

        if (currentResultIds.Count < 2)
        {
            await SupersedeDuplicateCaseAsync(db, determinationId, now, cancellationToken);
        }

        bool hasOpenCase = await db.ReviewCases.AnyAsync(
            c => c.ProtocolDeterminationId == determinationId && c.Status == ReviewCaseStatus.Open, cancellationToken);
        determination.State = DeterminationStatus.Decide(currentResultIds.Count, determination.ChosenResultId is not null, hasOpenCase);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SupersedeDuplicateCaseAsync(LabDbContext db, long determinationId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        string duplicateType = ReviewCaseType.Duplicate.ToString();
        await db.ReviewCases
            .Where(c => c.ProtocolDeterminationId == determinationId && c.Type == duplicateType && c.Status == ReviewCaseStatus.Open)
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
            db.AuditEvents.Add(new AuditEvent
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
            });
        }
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
