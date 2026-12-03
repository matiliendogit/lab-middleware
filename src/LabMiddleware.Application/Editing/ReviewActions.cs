using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Editing;

namespace LabMiddleware.Application.Editing;

/// <summary>
/// Las decisiones del operador sobre los casos de una determinación (doc 06 §5, §6.2 y §6bis): elegir en un
/// duplicado, confirmar una dilución y aceptar un aviso de una calculada.
/// </summary>
public sealed class ReviewActions(IEditStore store, ResultValueEditor values)
{
    private const string DeterminationEntity = "ProtocolDetermination";
    private const string CaseEntity = "ReviewCase";

    /// <summary>Los avisos que el operador puede aceptar sin cambiar el valor (doc 06 §6bis).</summary>
    private static readonly ReviewCaseType[] AcceptableWarnings =
    [
        ReviewCaseType.LdlCriteriaNotMet,
        ReviewCaseType.CorrectedCalciumNotApplicable,
        ReviewCaseType.CalculatedCriteriaUnverifiable,
        ReviewCaseType.OperandModified,
    ];

    /// <summary>
    /// R18: el operador elige qué resultado va a la hoja. Si el elegido viene de una muestra con DIL y todavía no
    /// tiene factor, se aplica el factor (por defecto, el propuesto): así se confirma junto con la elección (D25).
    /// </summary>
    /// <param name="expectedVersion">La versión de la determinación que vio el operador.</param>
    /// <param name="factor">El factor a confirmar; null para usar el propuesto.</param>
    public async Task<EditOutcome> ChooseResultAsync(
        long determinationId, uint expectedVersion, long resultId, decimal? factor, string? note, OperatorContext who, CancellationToken cancellationToken)
    {
        DeterminationForReview? determination = await store.GetDeterminationAsync(determinationId, cancellationToken);
        if (determination is null)
        {
            return EditOutcome.Rejected("La determinación no existe.");
        }

        if (determination.Version != expectedVersion)
        {
            return EditOutcome.Conflict(ResultValueEditor.ConflictMessage);
        }

        if (determination.Results.Count < 2)
        {
            return EditOutcome.Rejected("La determinación tiene un solo resultado: no hay nada que elegir.");
        }

        EditableResult? chosen = determination.Results.FirstOrDefault(result => result.ResultId == resultId);
        if (chosen is null)
        {
            return EditOutcome.Rejected($"El resultado {resultId} no está asignado a esta determinación.");
        }

        var changes = new EditChanges();
        changes.ChosenResults.Add(new ChosenResult(determination.Id, expectedVersion, resultId));
        changes.DeterminationsToRefresh.Add(determination.Id);
        changes.AuditEntries.Add(new AuditEntry(
            "ChooseResult", DeterminationEntity, determination.Id, new { determination.ChosenResultId }, new { ChosenResultId = resultId }));

        foreach (CaseInfo openCase in determination.OpenCases)
        {
            bool isDecidedByTheChoice = openCase.Type is ReviewCaseType.Duplicate or ReviewCaseType.DilutionToConfirm;
            if (isDecidedByTheChoice)
            {
                changes.CasesToClose.Add(new CaseToClose(openCase.Id, ExpectedVersion: null, $"Se eligió el resultado {resultId}."));
            }
        }

        List<string> warnings = [];
        bool needsFactor = chosen.DilutionText is not null && chosen.CurrentState.DilutionFactor is null;
        if (needsFactor)
        {
            EditOutcome? rejection = AddFactorToConfirm(changes, chosen, factor ?? chosen.ProposedDilutionFactor, note);
            if (rejection is not null)
            {
                return rejection;
            }

            await values.AddOperandCasesAsync(changes, [chosen], cancellationToken);
            warnings = ResultValueEditor.AutomaticDilutionWarnings([chosen]);
        }
        else if (factor is not null)
        {
            return EditOutcome.Rejected("Solo se confirma un factor para un resultado de una muestra con DIL sin factor.");
        }

        return await values.SaveAsync(changes, who, warnings, cancellationToken);
    }

    /// <summary>D25: confirma el factor propuesto (o el que corrija el operador) de una "dilución a confirmar".</summary>
    /// <param name="expectedVersion">La versión del caso que vio el operador.</param>
    /// <param name="factor">El factor a aplicar; null para usar el propuesto.</param>
    public async Task<EditOutcome> ConfirmDilutionAsync(
        long caseId, uint expectedVersion, decimal? factor, string? note, OperatorContext who, CancellationToken cancellationToken)
    {
        (CaseInfo? dilutionCase, EditOutcome? failure) = await LoadOpenCaseAsync(caseId, expectedVersion, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        if (dilutionCase!.Type != ReviewCaseType.DilutionToConfirm)
        {
            return EditOutcome.Rejected("El caso no es una dilución a confirmar.");
        }

        long? resultId = dilutionCase.Proposal?.PreselectedResultId;
        IReadOnlyList<EditableResult> found = resultId is null ? [] : await store.GetResultsAsync([resultId.Value], cancellationToken);
        if (found.Count == 0)
        {
            return EditOutcome.Rejected("El caso no tiene el resultado diluido.");
        }

        EditableResult result = found[0];
        var changes = new EditChanges();
        changes.CasesToClose.Add(new CaseToClose(dilutionCase.Id, expectedVersion, "Factor confirmado."));
        changes.AuditEntries.Add(new AuditEntry("ConfirmDilution", CaseEntity, dilutionCase.Id, null, new { ResultId = result.ResultId }));

        EditOutcome? rejection = AddFactorToConfirm(changes, result, factor ?? result.ProposedDilutionFactor, note);
        if (rejection is not null)
        {
            return rejection;
        }

        await values.AddOperandCasesAsync(changes, [result], cancellationToken);
        return await values.SaveAsync(changes, who, ResultValueEditor.AutomaticDilutionWarnings([result]), cancellationToken);
    }

    /// <summary>
    /// El operador deja el valor como está ante un aviso de una calculada (criterio no cumplido, no aplica, no se pudo
    /// verificar, operando modificado). Si quiere cambiarlo, corrige o marca dudoso con <see cref="ResultValueEditor"/>.
    /// </summary>
    public async Task<EditOutcome> AcceptWarningAsync(long caseId, uint expectedVersion, string? note, OperatorContext who, CancellationToken cancellationToken)
    {
        (CaseInfo? warning, EditOutcome? failure) = await LoadOpenCaseAsync(caseId, expectedVersion, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        if (!AcceptableWarnings.Contains(warning!.Type))
        {
            return EditOutcome.Rejected("Este caso no se acepta sin más: necesita una decisión sobre el resultado.");
        }

        var changes = new EditChanges();
        changes.CasesToClose.Add(new CaseToClose(warning.Id, expectedVersion, note ?? "Aceptado sin cambios."));
        changes.AuditEntries.Add(new AuditEntry("AcceptWarning", CaseEntity, warning.Id, null, new { Type = warning.Type.ToString(), Note = note }));
        if (warning.DeterminationId is not null)
        {
            changes.DeterminationsToRefresh.Add(warning.DeterminationId.Value);
        }

        return await values.SaveAsync(changes, who, [], cancellationToken);
    }

    private async Task<(CaseInfo? Case, EditOutcome? Failure)> LoadOpenCaseAsync(long caseId, uint expectedVersion, CancellationToken cancellationToken)
    {
        CaseInfo? reviewCase = await store.GetCaseAsync(caseId, cancellationToken);
        if (reviewCase is null)
        {
            return (null, EditOutcome.Rejected("El caso no existe."));
        }

        // Si otro puesto ya lo cerró o lo cambió, este operador estaba mirando algo viejo.
        if (!reviewCase.IsOpen || reviewCase.Version != expectedVersion)
        {
            return (null, EditOutcome.Conflict(ResultValueEditor.ConflictMessage));
        }

        return (reviewCase, null);
    }

    /// <summary>Suma la versión con el factor de una muestra con DIL, o dice por qué no se puede.</summary>
    private static EditOutcome? AddFactorToConfirm(EditChanges changes, EditableResult result, decimal? factor, string? note)
    {
        if (factor is null || !DilutionFactor.IsValid(factor.Value))
        {
            return EditOutcome.Rejected("Falta el factor de la dilución, o no es mayor que 1.");
        }

        EditOutcome? rejection = ResultValueEditor.CheckFactorCanBeApplied(result);
        if (rejection is not null)
        {
            return rejection;
        }

        ResultValueEditor.AddVersion(changes, result, EditReason.ManualDilution, result.CurrentState.WithFactor(factor.Value), note);
        return null;
    }
}
