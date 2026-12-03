using LabMiddleware.Application.Cross;
using LabMiddleware.Domain.Cross;

namespace LabMiddleware.Application.Editing;

/// <summary>Qué pasó con un resultado al asignar una muestra entera.</summary>
public enum SampleAssignmentResult
{
    Assigned,

    /// <summary>No se pudo (prueba no pedida o sin mapeo): queda en "sin asignar" con su caso.</summary>
    NotAssigned,

    AlreadyAssigned,
}

/// <param name="Detail">Por qué no se asignó; null si se asignó.</param>
public sealed record SampleAssignmentLine(long ResultId, string TestCode, SampleAssignmentResult Result, string? Detail);

/// <summary>El resultado de asignar una muestra, con el detalle de cada resultado (doc 06 §4).</summary>
public sealed record SampleAssignmentOutcome(EditOutcome Outcome, IReadOnlyList<SampleAssignmentLine> Lines);

/// <summary>
/// Lo que el operador decide sobre la asignación (doc 06 §4): asignar un resultado o una muestra entera a un
/// protocolo, desasignar y descartar. El cruce automático no deshace estas decisiones.
/// </summary>
public sealed class AssignmentActions(ICrossStore crossStore, IEditStore editStore)
{
    private const string ResultEntity = "ReceivedResult";
    private const string SampleEntity = "DeviceSample";
    private const string CaseEntity = "ReviewCase";

    /// <summary>
    /// Asigna el resultado al protocolo. Si ya estaba asignado en otro lado, la asignación anterior queda no vigente
    /// (reasignar). Se resuelven los casos abiertos del resultado.
    /// </summary>
    /// <param name="expectedAssignmentId">La asignación vigente que vio el operador; null si lo vio sin asignar.</param>
    public async Task<EditOutcome> AssignResultAsync(
        long resultId, long? expectedAssignmentId, string protocolNumber, OperatorContext who, CancellationToken cancellationToken)
    {
        IReadOnlyList<EditableResult> found = await editStore.GetResultsAsync([resultId], cancellationToken);
        if (found.Count == 0)
        {
            return EditOutcome.Rejected("El resultado no existe.");
        }

        EditableResult current = found[0];
        if (current.Assignment?.AssignmentId != expectedAssignmentId)
        {
            return EditOutcome.Conflict(ResultValueEditor.ConflictMessage);
        }

        IReadOnlyList<CandidateProtocol> protocols = await crossStore.GetCandidateProtocolsAsync([protocolNumber], cancellationToken);
        if (protocols.Count == 0)
        {
            return EditOutcome.Rejected($"No existe el protocolo {protocolNumber}.");
        }

        IReadOnlyList<ResultToCross> toCross = await crossStore.GetResultsToCrossAsync([resultId], cancellationToken);
        if (toCross.Count == 0)
        {
            return EditOutcome.Rejected("El resultado todavía no está en una muestra: se puede asignar en unos segundos.");
        }

        Catalogs catalogs = await crossStore.LoadCatalogsAsync(cancellationToken);
        CrossDecision decision = CrossRules.EvaluateManual(toCross[0], catalogs.Tests, protocols[0]);
        if (decision is OpenResultCase notPossible)
        {
            return EditOutcome.Rejected(notPossible.Reason);
        }

        var assignment = (AssignResult)decision;
        if (current.Assignment?.DeterminationId == assignment.DeterminationId)
        {
            return EditOutcome.Rejected("El resultado ya está asignado a esa determinación.");
        }

        var changes = new EditChanges();
        if (current.Assignment is not null)
        {
            changes.AssignmentsToEnd.Add(current.Assignment.AssignmentId);
            changes.DeterminationsToRefresh.Add(current.Assignment.DeterminationId);
        }

        AddAssignment(changes, resultId, assignment);
        await AddResultCasesToCloseAsync(changes, [resultId], $"Asignado a mano al protocolo {protocolNumber}.", cancellationToken);
        changes.AuditEntries.Add(new AuditEntry(
            "AssignManually",
            ResultEntity,
            resultId,
            new { current.Assignment?.DeterminationId },
            new { ProtocolNumber = protocolNumber, assignment.DeterminationId }));

        return await SaveAsync(changes, who, cancellationToken);
    }

    /// <summary>
    /// Atajo de doc 06 §4: asigna de una vez los resultados sin asignar de la muestra. Los que el protocolo no pide (o
    /// que no tienen mapeo) quedan en "sin asignar" con su caso. Se resuelven los casos de la muestra (por ejemplo, el
    /// PID-5 con un error de tipeo). O se guarda todo o nada.
    /// </summary>
    public async Task<SampleAssignmentOutcome> AssignSampleAsync(long sampleId, string protocolNumber, OperatorContext who, CancellationToken cancellationToken)
    {
        SampleInfo? sample = await editStore.GetSampleAsync(sampleId, cancellationToken);
        if (sample is null)
        {
            return new SampleAssignmentOutcome(EditOutcome.Rejected("La muestra no existe."), []);
        }

        IReadOnlyList<CandidateProtocol> protocols = await crossStore.GetCandidateProtocolsAsync([protocolNumber], cancellationToken);
        if (protocols.Count == 0)
        {
            return new SampleAssignmentOutcome(EditOutcome.Rejected($"No existe el protocolo {protocolNumber}."), []);
        }

        IReadOnlyList<EditableResult> results = await editStore.GetResultsAsync(sample.ResultIds, cancellationToken);
        IReadOnlyList<ResultToCross> toCross = await crossStore.GetResultsToCrossAsync(sample.ResultIds, cancellationToken);
        Catalogs catalogs = await crossStore.LoadCatalogsAsync(cancellationToken);

        var changes = new EditChanges();
        List<SampleAssignmentLine> lines = DecideEachResult(changes, results, toCross, catalogs, protocols[0]);
        if (lines.All(line => line.Result == SampleAssignmentResult.AlreadyAssigned))
        {
            return new SampleAssignmentOutcome(EditOutcome.Rejected("Todos los resultados de la muestra ya estaban asignados."), lines);
        }

        string resolution = $"Muestra asignada a mano al protocolo {protocolNumber}.";
        foreach (CaseInfo sampleCase in sample.OpenCases)
        {
            changes.CasesToClose.Add(new CaseToClose(sampleCase.Id, ExpectedVersion: null, resolution));
        }

        List<long> handledIds = lines.Where(line => line.Result != SampleAssignmentResult.AlreadyAssigned).Select(line => line.ResultId).ToList();
        await AddResultCasesToCloseAsync(changes, handledIds, resolution, cancellationToken);
        changes.AuditEntries.Add(new AuditEntry("AssignSample", SampleEntity, sampleId, null, new { ProtocolNumber = protocolNumber, Lines = lines }));

        EditOutcome outcome = await SaveAsync(changes, who, cancellationToken);
        return new SampleAssignmentOutcome(outcome, lines);
    }

    /// <summary>
    /// Desasigna (doc 06 §4). La asignación queda no vigente, nunca se borra, y el resultado va a "sin asignar": el
    /// cruce no lo vuelve a asignar solo.
    /// </summary>
    public async Task<EditOutcome> UnassignAsync(long resultId, long expectedAssignmentId, string? reason, OperatorContext who, CancellationToken cancellationToken)
    {
        IReadOnlyList<EditableResult> found = await editStore.GetResultsAsync([resultId], cancellationToken);
        if (found.Count == 0)
        {
            return EditOutcome.Rejected("El resultado no existe.");
        }

        AssignedTo? assignment = found[0].Assignment;
        if (assignment is null || assignment.AssignmentId != expectedAssignmentId)
        {
            return EditOutcome.Conflict(ResultValueEditor.ConflictMessage);
        }

        var changes = new EditChanges();
        changes.AssignmentsToEnd.Add(assignment.AssignmentId);
        changes.DeterminationsToRefresh.Add(assignment.DeterminationId);
        changes.CasesToOpen.Add(new NewReviewCase(ReviewCaseType.UnassignedByOperator, reason ?? "Desasignado por el operador.", ReceivedResultId: resultId));
        changes.AuditEntries.Add(new AuditEntry("Unassign", ResultEntity, resultId, new { assignment.DeterminationId }, new { Reason = reason }));
        return await SaveAsync(changes, who, cancellationToken);
    }

    /// <summary>
    /// Descarta un caso con su motivo (doc 06 §4; doc 07 §2.3), por ejemplo, una muestra de prueba. Queda registrado y
    /// lo que el caso tenía no se vuelve a cruzar. Los casos de una determinación se resuelven eligiendo o aceptando.
    /// </summary>
    public async Task<EditOutcome> DiscardCaseAsync(long caseId, uint expectedVersion, string reason, OperatorContext who, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return EditOutcome.Rejected("Para descartar hace falta un motivo.");
        }

        CaseInfo? reviewCase = await editStore.GetCaseAsync(caseId, cancellationToken);
        if (reviewCase is null)
        {
            return EditOutcome.Rejected("El caso no existe.");
        }

        if (!reviewCase.IsOpen || reviewCase.Version != expectedVersion)
        {
            return EditOutcome.Conflict(ResultValueEditor.ConflictMessage);
        }

        if (reviewCase.DeterminationId is not null)
        {
            return EditOutcome.Rejected("Un caso de una determinación no se descarta: se elige un resultado o se acepta el aviso.");
        }

        var changes = new EditChanges();
        changes.CasesToClose.Add(new CaseToClose(caseId, expectedVersion, reason.Trim(), IsDiscarded: true));
        changes.AuditEntries.Add(new AuditEntry("DiscardCase", CaseEntity, caseId, null, new { Type = reviewCase.Type.ToString(), Reason = reason.Trim() }));
        return await SaveAsync(changes, who, cancellationToken);
    }

    /// <summary>
    /// Decide resultado por resultado. Los que se asignan en esta misma acción cuentan para los siguientes: si dos
    /// resultados de la muestra van a la misma determinación, el segundo es un duplicado (R18).
    /// </summary>
    private static List<SampleAssignmentLine> DecideEachResult(
        EditChanges changes, IReadOnlyList<EditableResult> results, IReadOnlyList<ResultToCross> toCross, Catalogs catalogs, CandidateProtocol protocol)
    {
        var lines = new List<SampleAssignmentLine>();
        var lastCaseByDetermination = new Dictionary<long, DeterminationCase>();

        foreach (EditableResult result in results)
        {
            ResultToCross? crossable = toCross.FirstOrDefault(candidate => candidate.ResultId == result.ResultId);
            if (result.Assignment is not null || crossable is null)
            {
                lines.Add(new SampleAssignmentLine(result.ResultId, result.TestCode, SampleAssignmentResult.AlreadyAssigned, null));
                continue;
            }

            CrossDecision decision = CrossRules.EvaluateManual(crossable, catalogs.Tests, protocol);
            if (decision is OpenResultCase notPossible)
            {
                changes.CasesToOpen.Add(new NewReviewCase(notPossible.Type, notPossible.Reason, ReceivedResultId: result.ResultId, Proposal: notPossible.Proposal));
                lines.Add(new SampleAssignmentLine(result.ResultId, result.TestCode, SampleAssignmentResult.NotAssigned, notPossible.Reason));
                continue;
            }

            var assignment = (AssignResult)decision;
            changes.NewAssignments.Add(new NewManualAssignment(result.ResultId, assignment.DeterminationId, assignment.Rule));
            changes.DeterminationsToRefresh.Add(assignment.DeterminationId);

            // El último caso de cada determinación ya incluye a todos sus resultados.
            if (assignment.Case is not null)
            {
                lastCaseByDetermination[assignment.DeterminationId] = assignment.Case;
            }

            var added = new AssignedResult(result.ResultId, IsManualDilution: result.DilutionText is not null, result.TestCode);
            protocol = WithAssignedResult(protocol, assignment.DeterminationId, added);
            lines.Add(new SampleAssignmentLine(result.ResultId, result.TestCode, SampleAssignmentResult.Assigned, null));
        }

        foreach (KeyValuePair<long, DeterminationCase> determinationCase in lastCaseByDetermination)
        {
            changes.DeterminationCasesToOpen.Add(new DeterminationCaseToOpen(determinationCase.Key, determinationCase.Value));
        }

        return lines;
    }

    private static CandidateProtocol WithAssignedResult(CandidateProtocol protocol, long determinationId, AssignedResult added)
    {
        var determinations = new List<CandidateDetermination>();
        foreach (CandidateDetermination determination in protocol.Determinations)
        {
            if (determination.Id == determinationId)
            {
                determinations.Add(determination with { AssignedResults = [.. determination.AssignedResults, added] });
            }
            else
            {
                determinations.Add(determination);
            }
        }

        return protocol with { Determinations = determinations };
    }

    private static void AddAssignment(EditChanges changes, long resultId, AssignResult assignment)
    {
        changes.NewAssignments.Add(new NewManualAssignment(resultId, assignment.DeterminationId, assignment.Rule));
        changes.DeterminationsToRefresh.Add(assignment.DeterminationId);
        if (assignment.Case is not null)
        {
            changes.DeterminationCasesToOpen.Add(new DeterminationCaseToOpen(assignment.DeterminationId, assignment.Case));
        }
    }

    /// <summary>Los casos abiertos de esos resultados quedan resueltos por la decisión del operador.</summary>
    private async Task AddResultCasesToCloseAsync(EditChanges changes, IReadOnlyList<long> resultIds, string resolution, CancellationToken cancellationToken)
    {
        IReadOnlyList<CaseInfo> openCases = await editStore.GetOpenResultCasesAsync(resultIds, cancellationToken);
        foreach (CaseInfo openCase in openCases)
        {
            changes.CasesToClose.Add(new CaseToClose(openCase.Id, ExpectedVersion: null, resolution));
        }
    }

    private async Task<EditOutcome> SaveAsync(EditChanges changes, OperatorContext who, CancellationToken cancellationToken)
    {
        bool saved = await editStore.SaveAsync(changes, who, cancellationToken);
        return saved ? EditOutcome.Applied([]) : EditOutcome.Conflict(ResultValueEditor.ConflictMessage);
    }
}
