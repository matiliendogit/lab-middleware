using LabMiddleware.Application.Editing;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Editing;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Persistence.Entities;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// Escenarios de doc 08 §2.3 que cubre H9a (9, 11 y 14) y las acciones del operador sobre valores y casos, con el
/// camino real contra PostgreSQL. Los resultados del mock 01 tienen los ids 1 a 12 (ver <see cref="ScenarioMessages"/>).
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class EditScenarioTests
{
    private const long Glucose = 1;
    private const long Urea = 2;
    private const long Creatinine = 3;
    private const long TotalBilirubin = 7;
    private const long DilutedUrea = 13;
    private const string Lezano = "167541";

    private static readonly OperatorContext Station = OperatorContext.Anonymous;

    private PipelineTestHost _pipeline = null!;

    [SetUp]
    public async Task StartPipelineAsync()
    {
        _pipeline = await PipelineTestHost.StartAsync();
    }

    [TearDown]
    public async Task StopPipelineAsync()
    {
        await _pipeline.DisposeAsync();
    }

    [Test]
    public async Task Scenario09_FactorOnSeveralResultsOfADilutedSample_CalculatesMarksAndKeepsTheOriginal()
    {
        // Doc 06 §6.2: la muestra 167541 DIL 1/5 trae GLU, UREA y CREA, cada una con su "dilución a confirmar".
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendMessagesAsync(ScenarioMessages.DilutedSampleMessages(3));
        await _pipeline.CrossAsync();

        EditOutcome outcome = await _pipeline.Values.ApplyFactorAsync(
            [new ValueEdit(Glucose, 0), new ValueEdit(Urea, 0), new ValueEdit(Creatinine, 0)], 5m, null, Station, CancellationToken.None);

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(outcome.Warnings, Is.EqualTo(new[] { ResultValueEditor.AutomaticDilutionWarning }));
        Assert.That(await CurrentValueAsync(Glucose), Is.EqualTo(4.5m));
        Assert.That(await CurrentValueAsync(Urea), Is.EqualTo(6.15m));
        Assert.That(await CurrentValueAsync(Creatinine), Is.EqualTo(13.5m));
        Assert.That(await PipelineTestHost.ReceivedValueAsync(Urea), Is.EqualTo(1.23m), "El valor recibido no cambia.");
        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty, "Aplicar el factor confirma las diluciones.");
        Assert.That((await PipelineTestHost.DeterminationAsync(Lezano, "902")).State, Is.EqualTo(DeterminationState.Received));
    }

    [Test]
    public async Task Scenario09_TheMarkIsOnEveryEditedValue()
    {
        await SendRoutineWithPdfAsync();

        await _pipeline.Values.ApplyFactorAsync([new ValueEdit(Glucose, 0)], 2m, null, Station, CancellationToken.None);

        ValueVersionView version = (await _pipeline.Values.GetHistoryAsync(Glucose, CancellationToken.None)).Single();
        DisplayedValue shown = DisplayedValue.From(0.9m, "0.900000", version.State, isChosenAmongSeveral: false);
        Assert.That(shown, Is.EqualTo(new DisplayedValue(1.8m, null, HasMark: true)));
    }

    [Test]
    public async Task RestoreOriginal_AfterFactorAndCorrection_KeepsTheHistoryAndRemovesTheMark()
    {
        // D6: volver atrás es una versión más; el historial conserva todo.
        await SendRoutineWithPdfAsync();
        await _pipeline.Values.ApplyFactorAsync([new ValueEdit(Glucose, 0)], 2m, null, Station, CancellationToken.None);
        await _pipeline.Values.CorrectValueAsync(new ValueEdit(Glucose, 1), "1,1", "Repetida a mano", Station, CancellationToken.None);

        EditOutcome outcome = await _pipeline.Values.RestoreOriginalAsync(new ValueEdit(Glucose, 2), null, Station, CancellationToken.None);

        IReadOnlyList<ValueVersionView> history = await _pipeline.Values.GetHistoryAsync(Glucose, CancellationToken.None);
        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(history.Select(v => v.Reason), Is.EqualTo(new[] { EditReason.ManualDilution, EditReason.Correction, EditReason.RestoredOriginal }));
        Assert.That(history.Select(v => v.DisplayedValue), Is.EqualTo(new decimal?[] { 1.8m, 1.1m, 0.9m }));
        Assert.That(history[^1].State.HasChanges, Is.False);
    }

    [Test]
    public async Task Scenario11_EditWithAnOldVersion_GetsAConflictAndSavesNothing()
    {
        // Dos puestos ven la glucosa sin versiones; el primero corrige y el segundo intenta aplicar un factor.
        await SendRoutineWithPdfAsync();
        await _pipeline.Values.CorrectValueAsync(new ValueEdit(Glucose, 0), "1.1", null, Station, CancellationToken.None);

        EditOutcome second = await _pipeline.Values.ApplyFactorAsync([new ValueEdit(Glucose, 0)], 2m, null, Station, CancellationToken.None);

        Assert.That(second.Status, Is.EqualTo(EditStatus.Conflict));
        Assert.That(await _pipeline.Values.GetHistoryAsync(Glucose, CancellationToken.None), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Scenario11_TwoStationsSavingAtTheSameTime_OnlyOneSaves()
    {
        await SendRoutineWithPdfAsync();

        EditOutcome[] outcomes = await Task.WhenAll(
            _pipeline.Values.CorrectValueAsync(new ValueEdit(Glucose, 0), "1,1", null, Station, CancellationToken.None),
            _pipeline.Values.CorrectValueAsync(new ValueEdit(Glucose, 0), "1,2", null, Station, CancellationToken.None));

        Assert.That(outcomes.Count(o => o.Status == EditStatus.Applied), Is.EqualTo(1));
        Assert.That(outcomes.Count(o => o.Status == EditStatus.Conflict), Is.EqualTo(1));
        Assert.That(await _pipeline.Values.GetHistoryAsync(Glucose, CancellationToken.None), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Scenario11_ChoosingWithAnOldDeterminationVersion_GetsAConflict()
    {
        await SendUreaDuplicateAsync();
        uint seenVersion = (await PipelineTestHost.DeterminationAsync(Lezano, "902")).Version;
        long determinationId = (await PipelineTestHost.DeterminationAsync(Lezano, "902")).Id;
        await _pipeline.Reviews.ChooseResultAsync(determinationId, seenVersion, Urea, null, null, Station, CancellationToken.None);

        EditOutcome second = await _pipeline.Reviews.ChooseResultAsync(determinationId, seenVersion, DilutedUrea, null, null, Station, CancellationToken.None);

        Assert.That(second.Status, Is.EqualTo(EditStatus.Conflict));
        Assert.That((await PipelineTestHost.DeterminationAsync(Lezano, "902")).ChosenResultId, Is.EqualTo(Urea));
    }

    [Test]
    public async Task Scenario14_FactorOnBtAfterBiArrived_PutsBiInReview()
    {
        // Doc 06 §6bis: la BI que mandó el equipo ya no es coherente con la BT diluida. No se recalcula (D23).
        await SendRoutineWithPdfAsync();

        await _pipeline.Values.ApplyFactorAsync([new ValueEdit(TotalBilirubin, 0)], 2m, null, Station, CancellationToken.None);

        ReviewCase operandCase = (await _pipeline.OpenCasesAsync()).Single();
        ProtocolDetermination bilirubinI = await PipelineTestHost.DeterminationAsync(Lezano, "481", "BI");
        Assert.That(operandCase.Type, Is.EqualTo(nameof(ReviewCaseType.OperandModified)));
        Assert.That(operandCase.ProtocolDeterminationId, Is.EqualTo(bilirubinI.Id));
        Assert.That(bilirubinI.State, Is.EqualTo(DeterminationState.InReview));
        Assert.That((await PipelineTestHost.DeterminationAsync(Lezano, "481", "BT")).State, Is.EqualTo(DeterminationState.Received));
    }

    [Test]
    public async Task Scenario14_AcceptingTheOperandWarning_ReceivesTheCalculatedAgain()
    {
        await SendRoutineWithPdfAsync();
        await _pipeline.Values.ApplyFactorAsync([new ValueEdit(TotalBilirubin, 0)], 2m, null, Station, CancellationToken.None);
        ReviewCase operandCase = (await _pipeline.OpenCasesAsync()).Single();

        EditOutcome outcome = await _pipeline.Reviews.AcceptWarningAsync(operandCase.Id, operandCase.Version, null, Station, CancellationToken.None);

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty);
        Assert.That((await PipelineTestHost.DeterminationAsync(Lezano, "481", "BI")).State, Is.EqualTo(DeterminationState.Received));
    }

    [Test]
    public async Task MarkingDoubtful_DoesNotPutCalculatedTestsInReview()
    {
        await SendRoutineWithPdfAsync();

        await _pipeline.Values.SetDoubtfulAsync(new ValueEdit(TotalBilirubin, 0), true, null, Station, CancellationToken.None);

        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty, "El valor no cambió: la BI sigue siendo coherente.");
    }

    [Test]
    public async Task ChooseTheDilutedResult_ConfirmsItsFactor()
    {
        // D25: en el duplicado de la urea se elige la muestra con DIL 1/5; su factor se confirma con la elección.
        await SendUreaDuplicateAsync();
        ProtocolDetermination urea = await PipelineTestHost.DeterminationAsync(Lezano, "902");

        EditOutcome outcome = await _pipeline.Reviews.ChooseResultAsync(urea.Id, urea.Version, DilutedUrea, null, null, Station, CancellationToken.None);

        ProtocolDetermination after = await PipelineTestHost.DeterminationAsync(Lezano, "902");
        IReadOnlyList<ValueVersionView> history = await _pipeline.Values.GetHistoryAsync(DilutedUrea, CancellationToken.None);
        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(history.Single().State.DilutionFactor, Is.EqualTo(5m));
        Assert.That(after.ChosenResultId, Is.EqualTo(DilutedUrea));
        Assert.That(after.State, Is.EqualTo(DeterminationState.Received));
        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty);
    }

    [Test]
    public async Task ChooseThePureResult_LeavesTheDilutedOneWithoutFactor()
    {
        await SendUreaDuplicateAsync();
        ProtocolDetermination urea = await PipelineTestHost.DeterminationAsync(Lezano, "902");

        await _pipeline.Reviews.ChooseResultAsync(urea.Id, urea.Version, Urea, null, null, Station, CancellationToken.None);

        Assert.That(await _pipeline.Values.GetHistoryAsync(DilutedUrea, CancellationToken.None), Is.Empty);
        Assert.That((await PipelineTestHost.DeterminationAsync(Lezano, "902")).State, Is.EqualTo(DeterminationState.Received));
    }

    [Test]
    public async Task ConfirmDilution_AppliesTheProposedFactor()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendAsync(TestPaths.ReadMock("03_167541_dilucion.bin"), 1);
        await _pipeline.CrossAsync();
        ReviewCase dilution = (await _pipeline.OpenCasesAsync()).Single();

        EditOutcome outcome = await _pipeline.Reviews.ConfirmDilutionAsync(dilution.Id, dilution.Version, null, null, Station, CancellationToken.None);

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That((await _pipeline.Values.GetHistoryAsync(1, CancellationToken.None)).Single().State.DilutionFactor, Is.EqualTo(5m));
        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty);
        Assert.That((await PipelineTestHost.DeterminationAsync(Lezano, "902")).State, Is.EqualTo(DeterminationState.Received));
    }

    [Test]
    public async Task AcceptLdlCriteria_KeepsTheValueAndReceivesIt()
    {
        await _pipeline.DropPdfAsync(ScenarioMessages.LipidsProtocol);
        await _pipeline.SendMessagesAsync(
        [
            ScenarioMessages.LipidsMessage("876", "TG", "180", "mg/dL"),
            ScenarioMessages.LipidsMessage("10402", "LDLc", "100", "mg/dL"),
        ]);
        await _pipeline.CrossAsync();
        ReviewCase criteria = (await _pipeline.OpenCasesAsync()).Single();

        await _pipeline.Reviews.AcceptWarningAsync(criteria.Id, criteria.Version, "Sin muestra para LDL directa", Station, CancellationToken.None);

        Assert.That((await PipelineTestHost.DeterminationAsync(ScenarioMessages.LipidsProtocolNumber, "1040")).State, Is.EqualTo(DeterminationState.Received));
        Assert.That(await _pipeline.Values.GetHistoryAsync(2, CancellationToken.None), Is.Empty);
    }

    [TestCase(1)]
    [TestCase(0.5)]
    public async Task FactorOfOneOrLess_IsRejectedAndSavesNothing(decimal factor)
    {
        await SendRoutineWithPdfAsync();

        EditOutcome outcome = await _pipeline.Values.ApplyFactorAsync([new ValueEdit(Glucose, 0)], factor, null, Station, CancellationToken.None);

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Rejected));
        Assert.That(await _pipeline.Values.GetHistoryAsync(Glucose, CancellationToken.None), Is.Empty);
    }

    [TestCase("1.250,5")]
    [TestCase("alto")]
    public async Task CorrectionThatIsNotANumber_IsRejectedAndSavesNothing(string typedValue)
    {
        await SendRoutineWithPdfAsync();

        EditOutcome outcome = await _pipeline.Values.CorrectValueAsync(new ValueEdit(Glucose, 0), typedValue, null, Station, CancellationToken.None);

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Rejected));
        Assert.That(await _pipeline.Values.GetHistoryAsync(Glucose, CancellationToken.None), Is.Empty);
    }

    [Test]
    public async Task EveryAction_LeavesItsAuditEvent()
    {
        await SendRoutineWithPdfAsync();
        await _pipeline.Values.ApplyFactorAsync([new ValueEdit(TotalBilirubin, 0)], 2m, null, Station, CancellationToken.None);
        await _pipeline.Values.SetDoubtfulAsync(new ValueEdit(Glucose, 0), true, null, Station, CancellationToken.None);
        ReviewCase operandCase = (await _pipeline.OpenCasesAsync()).Single();

        await _pipeline.Reviews.AcceptWarningAsync(operandCase.Id, operandCase.Version, null, Station, CancellationToken.None);

        Assert.That(await PipelineTestHost.AuditActionsAsync(), Is.EqualTo(new[] { "ValueManualDilution", "ValueDoubtful", "AcceptWarning" }));
    }

    [Test]
    public async Task Edits_NeverTouchTheImmutableLayer()
    {
        // "Terminado cuando" de H9 (doc 11): las ediciones van a la capa de interpretación.
        await SendUreaDuplicateAsync();
        string before = await PipelineTestHost.ImmutableLayerHashAsync();
        ProtocolDetermination urea = await PipelineTestHost.DeterminationAsync(Lezano, "902");

        await _pipeline.Reviews.ChooseResultAsync(urea.Id, urea.Version, DilutedUrea, null, null, Station, CancellationToken.None);
        await _pipeline.Values.ApplyFactorAsync([new ValueEdit(TotalBilirubin, 0)], 2m, null, Station, CancellationToken.None);
        await _pipeline.Values.CorrectValueAsync(new ValueEdit(Glucose, 0), "1,1", null, Station, CancellationToken.None);
        await _pipeline.Values.SetDoubtfulAsync(new ValueEdit(Creatinine, 0), true, null, Station, CancellationToken.None);
        await _pipeline.Values.RestoreOriginalAsync(new ValueEdit(Glucose, 1), null, Station, CancellationToken.None);

        Assert.That(await PipelineTestHost.ImmutableLayerHashAsync(), Is.EqualTo(before));
    }

    private async Task SendRoutineWithPdfAsync()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendAsync(ScenarioMessages.RoutineMock(), ScenarioMessages.RoutineMessageCount);
        await _pipeline.CrossAsync();
    }

    /// <summary>Mock 01 y después mock 03: la urea queda duplicada, con la diluida (id 13) preseleccionada.</summary>
    private async Task SendUreaDuplicateAsync()
    {
        await SendRoutineWithPdfAsync();
        await _pipeline.SendAsync(TestPaths.ReadMock("03_167541_dilucion.bin"), 1);
        await _pipeline.CrossAsync();
    }

    private async Task<decimal?> CurrentValueAsync(long resultId)
    {
        IReadOnlyList<ValueVersionView> history = await _pipeline.Values.GetHistoryAsync(resultId, CancellationToken.None);
        return history[^1].DisplayedValue;
    }
}
