using LabMiddleware.Application.Cross;
using LabMiddleware.Application.Results;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Editing;

namespace LabMiddleware.Application.Editing;

/// <summary>
/// Las ediciones del valor de un resultado (doc 06 §6 y §7): factor de dilución, corrección, dudoso y volver al
/// original. Cada una crea una versión nueva; lo recibido nunca se toca (regla 5 de CLAUDE.md).
/// </summary>
public sealed class ResultValueEditor(IEditStore store)
{
    public const string AutomaticDilutionWarning =
        "Verificar en el equipo que no haya diluido automáticamente: se multiplicaría dos veces (doc 06 §6.3).";

    public const string ConflictMessage = "Otro puesto cambió este dato antes: no se guardó nada. Hay que volver a leerlo.";

    private const string ResultEntity = "ReceivedResult";

    /// <summary>
    /// Aplica el mismo factor a uno o varios resultados (doc 06 §6.1: la pantalla permite seleccionar varios). O se
    /// aplica a todos o a ninguno. Si un resultado tenía una "dilución a confirmar", queda confirmada.
    /// </summary>
    public async Task<EditOutcome> ApplyFactorAsync(IReadOnlyList<ValueEdit> edits, decimal factor, string? note, OperatorContext who, CancellationToken cancellationToken)
    {
        if (!DilutionFactor.IsValid(factor))
        {
            return EditOutcome.Rejected("El factor es \"multiplicar por\" y tiene que ser mayor que 1.");
        }

        (List<EditableResult> results, EditOutcome? failure) = await LoadForEditAsync(edits, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        foreach (EditableResult result in results)
        {
            EditOutcome? rejection = CheckFactorCanBeApplied(result);
            if (rejection is not null)
            {
                return rejection;
            }
        }

        var changes = new EditChanges();
        foreach (EditableResult result in results)
        {
            AddVersion(changes, result, EditReason.ManualDilution, result.CurrentState.WithFactor(factor), note);
        }

        await AddDilutionCasesToCloseAsync(changes, results, factor, cancellationToken);
        await AddOperandCasesAsync(changes, results, cancellationToken);
        return await SaveAsync(changes, who, AutomaticDilutionWarnings(results), cancellationToken);
    }

    /// <summary>
    /// El operador tipea el valor correcto (motivo corrección). Reemplaza un factor anterior. Es también la única
    /// forma de cambiar un valor que el equipo ya diluyó (doc 06 §6.3).
    /// </summary>
    public async Task<EditOutcome> CorrectValueAsync(ValueEdit edit, string typedValue, string? note, OperatorContext who, CancellationToken cancellationToken)
    {
        if (!OperatorNumberParser.TryParse(typedValue, out decimal value))
        {
            return EditOutcome.Rejected("El valor tiene que ser un número, con coma o punto decimal y sin separador de miles.");
        }

        (List<EditableResult> results, EditOutcome? failure) = await LoadForEditAsync([edit], cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        EditableResult result = results[0];
        var changes = new EditChanges();
        AddVersion(changes, result, EditReason.Correction, result.CurrentState.WithCorrection(typedValue.Trim(), value), note);
        await AddOperandCasesAsync(changes, results, cancellationToken);
        return await SaveAsync(changes, who, [], cancellationToken);
    }

    /// <summary>Marca o desmarca el valor como dudoso, sin cambiarlo (doc 06 §7).</summary>
    public async Task<EditOutcome> SetDoubtfulAsync(ValueEdit edit, bool isDoubtful, string? note, OperatorContext who, CancellationToken cancellationToken)
    {
        (List<EditableResult> results, EditOutcome? failure) = await LoadForEditAsync([edit], cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        EditableResult result = results[0];
        if (result.CurrentState.IsDoubtful == isDoubtful)
        {
            return EditOutcome.Rejected(isDoubtful ? "El valor ya está marcado como dudoso." : "El valor no está marcado como dudoso.");
        }

        EditReason reason = isDoubtful ? EditReason.Doubtful : EditReason.DoubtfulRemoved;
        var changes = new EditChanges();
        AddVersion(changes, result, reason, result.CurrentState.WithDoubtful(isDoubtful), note);
        return await SaveAsync(changes, who, [], cancellationToken);
    }

    /// <summary>Vuelve al valor que mandó el equipo, sin factor, corrección ni marca. El historial conserva todo (D6).</summary>
    public async Task<EditOutcome> RestoreOriginalAsync(ValueEdit edit, string? note, OperatorContext who, CancellationToken cancellationToken)
    {
        (List<EditableResult> results, EditOutcome? failure) = await LoadForEditAsync([edit], cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        EditableResult result = results[0];
        if (!result.CurrentState.HasChanges)
        {
            return EditOutcome.Rejected("El resultado ya muestra el valor que mandó el equipo.");
        }

        var changes = new EditChanges();
        AddVersion(changes, result, EditReason.RestoredOriginal, ResultValueState.Original, note);
        await AddOperandCasesAsync(changes, results, cancellationToken);
        return await SaveAsync(changes, who, [], cancellationToken);
    }

    public Task<IReadOnlyList<ValueVersionView>> GetHistoryAsync(long resultId, CancellationToken cancellationToken)
    {
        return store.GetValueHistoryAsync(resultId, cancellationToken);
    }

    // ---- Pasos que comparte con ReviewActions ----

    /// <summary>Por qué no se le puede aplicar un factor a ese resultado; null si se puede.</summary>
    internal static EditOutcome? CheckFactorCanBeApplied(EditableResult result)
    {
        if (result.ValueDecimal is null)
        {
            return EditOutcome.Rejected($"El resultado {result.ResultId} no es un número: no se le puede aplicar un factor.");
        }

        // K4: el equipo ya diluyó; un factor manual multiplicaría dos veces. Solo se puede corregir el valor.
        if (result.AutomaticDilution == AutomaticDilution.Yes)
        {
            return EditOutcome.Rejected($"El equipo ya diluyó el resultado {result.ResultId}: solo se puede corregir el valor.");
        }

        return null;
    }

    internal static List<string> AutomaticDilutionWarnings(IReadOnlyList<EditableResult> results)
    {
        // P-D2: mientras no se sepa qué manda el equipo, la dilución automática es "desconocida" y se avisa.
        bool anyUnknown = results.Any(result => result.AutomaticDilution == AutomaticDilution.Unknown);
        return anyUnknown ? [AutomaticDilutionWarning] : [];
    }

    /// <summary>Suma la versión nueva y su evento de auditoría.</summary>
    internal static void AddVersion(EditChanges changes, EditableResult result, EditReason reason, ResultValueState newState, string? note)
    {
        DisplayedValue newValue = DisplayedValue.From(result.ValueDecimal, result.ValueText, newState, isChosenAmongSeveral: false);
        changes.ValueVersions.Add(new NewValueVersion(result.ResultId, result.CurrentVersion, reason, newState, newValue.Number, note));
        changes.AuditEntries.Add(new AuditEntry($"Value{reason}", ResultEntity, result.ResultId, result.CurrentState, newState));

        if (result.Assignment is not null)
        {
            changes.DeterminationsToRefresh.Add(result.Assignment.DeterminationId);
        }
    }

    /// <summary>
    /// D25: aplicar el factor a un resultado de una muestra con DIL es confirmar su "dilución a confirmar". Los casos
    /// que la acción ya cierra (con la versión que vio el operador) no se repiten.
    /// </summary>
    internal async Task AddDilutionCasesToCloseAsync(EditChanges changes, IReadOnlyList<EditableResult> results, decimal factor, CancellationToken cancellationToken)
    {
        List<long> determinationIds = AssignedDeterminationIds(results);
        IReadOnlyList<CaseInfo> openCases = await store.GetOpenDeterminationCasesAsync(determinationIds, cancellationToken);

        foreach (CaseInfo openCase in openCases)
        {
            bool isDilution = openCase.Type == ReviewCaseType.DilutionToConfirm;
            bool isAboutTheseResults = results.Any(result => openCase.Proposal?.ResultIds?.Contains(result.ResultId) == true);
            bool alreadyClosing = changes.CasesToClose.Any(toClose => toClose.CaseId == openCase.Id);
            if (isDilution && isAboutTheseResults && !alreadyClosing)
            {
                changes.CasesToClose.Add(new CaseToClose(openCase.Id, ExpectedVersion: null, $"Se aplicó el factor ×{factor}."));
            }
        }
    }

    /// <summary>
    /// Escenario 14 (doc 06 §6bis): si cambió el valor de un operando, las calculadas por el equipo que dependen de
    /// él en el mismo protocolo van a revisión. El middleware no las recalcula (D23).
    /// </summary>
    internal async Task AddOperandCasesAsync(EditChanges changes, IReadOnlyList<EditableResult> results, CancellationToken cancellationToken)
    {
        List<EditableResult> changedOperands = ResultsWhoseValueChanges(changes, results);
        if (changedOperands.Count == 0)
        {
            return;
        }

        List<long> protocolIds = changedOperands.Select(result => result.Assignment!.ProtocolId).Distinct().ToList();
        IReadOnlyList<AssignedCalculatedResult> calculated = await store.GetAssignedCalculatedResultsAsync(protocolIds, cancellationToken);

        var determinationsInReview = new HashSet<long>();
        foreach (AssignedCalculatedResult calculatedResult in calculated)
        {
            foreach (EditableResult operand in changedOperands)
            {
                bool sameProtocol = operand.Assignment!.ProtocolId == calculatedResult.ProtocolId;
                bool isOperand = CalculatedOperands.DependsOn(calculatedResult.TestCode, operand.Assignment.Determination);
                if (sameProtocol && isOperand && determinationsInReview.Add(calculatedResult.DeterminationId))
                {
                    string reason = $"Se modificó {operand.TestCode} después de que el equipo calculó {calculatedResult.TestName}: revisar.";
                    changes.CasesToOpen.Add(new NewReviewCase(ReviewCaseType.OperandModified, reason, DeterminationId: calculatedResult.DeterminationId));
                    changes.DeterminationsToRefresh.Add(calculatedResult.DeterminationId);
                }
            }
        }
    }

    internal async Task<EditOutcome> SaveAsync(EditChanges changes, OperatorContext who, IReadOnlyList<string> warnings, CancellationToken cancellationToken)
    {
        bool saved = await store.SaveAsync(changes, who, cancellationToken);
        return saved ? EditOutcome.Applied(warnings) : EditOutcome.Conflict(ConflictMessage);
    }

    /// <summary>Lee los resultados y controla que existan y que nadie los haya editado desde que el operador los vio.</summary>
    private async Task<(List<EditableResult> Results, EditOutcome? Failure)> LoadForEditAsync(IReadOnlyList<ValueEdit> edits, CancellationToken cancellationToken)
    {
        if (edits.Count == 0)
        {
            return ([], EditOutcome.Rejected("No se eligió ningún resultado."));
        }

        List<long> ids = edits.Select(edit => edit.ResultId).ToList();
        IReadOnlyList<EditableResult> found = await store.GetResultsAsync(ids, cancellationToken);

        var results = new List<EditableResult>();
        foreach (ValueEdit edit in edits)
        {
            EditableResult? result = found.FirstOrDefault(candidate => candidate.ResultId == edit.ResultId);
            if (result is null)
            {
                return ([], EditOutcome.Rejected($"El resultado {edit.ResultId} no existe."));
            }

            if (result.CurrentVersion != edit.ExpectedVersion)
            {
                return ([], EditOutcome.Conflict(ConflictMessage));
            }

            results.Add(result);
        }

        return (results, null);
    }

    /// <summary>Los resultados asignados cuyo valor mostrado cambia con las versiones nuevas (marcar dudoso no cuenta).</summary>
    private static List<EditableResult> ResultsWhoseValueChanges(EditChanges changes, IReadOnlyList<EditableResult> results)
    {
        var changed = new List<EditableResult>();
        foreach (EditableResult result in results)
        {
            NewValueVersion? version = changes.ValueVersions.FirstOrDefault(v => v.ResultId == result.ResultId);
            if (version is null || result.Assignment is null)
            {
                continue;
            }

            decimal? before = DisplayedValue.From(result.ValueDecimal, result.ValueText, result.CurrentState, false).Number;
            if (before != version.DisplayedValue)
            {
                changed.Add(result);
            }
        }

        return changed;
    }

    private static List<long> AssignedDeterminationIds(IReadOnlyList<EditableResult> results)
    {
        var ids = new List<long>();
        foreach (EditableResult result in results)
        {
            if (result.Assignment is not null && !ids.Contains(result.Assignment.DeterminationId))
            {
                ids.Add(result.Assignment.DeterminationId);
            }
        }

        return ids;
    }
}
