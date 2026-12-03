using LabMiddleware.Application.Editing;
using LabMiddleware.Application.Orders;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Persistence.Entities;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// Escenario 10 de doc 08 §2.3 y las decisiones del operador sobre la asignación (H9b): asignar a mano un
/// resultado o una muestra, desasignar, descartar, y crear o corregir protocolos. Contra PostgreSQL.
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class ManualAssignmentScenarioTests
{
    private const long Glucose = 1;
    private const long Urea = 2;
    private const string Lezano = "167541";
    private const int LactateMessageIndex = 3;

    private static readonly OperatorContext Station = OperatorContext.Anonymous;
    private static readonly OrderPatient LezanoPatient = new("LEZANO ARTURO OSCAR", "75", "GARCIA BEATRIZ", "I.N.S.S.J.P.");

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
    public async Task Scenario10_ManualProtocolWithAWrongNumber_WhenCorrected_AssignsTheResultsThatWereWaiting()
    {
        // Los resultados de 167541 esperan; el operador crea el protocolo a mano con un dígito mal.
        await _pipeline.SendAsync(ScenarioMessages.RoutineMock(), ScenarioMessages.RoutineMessageCount);
        await _pipeline.CrossAsync();
        await CreateManualProtocolAsync("167540", ("412", "GLUCOSA"), ("902", "UREA"));
        await _pipeline.CrossAsync();
        int assignedWithTheWrongNumber = await _pipeline.CurrentAssignmentCountAsync();
        Protocol wrong = await PipelineTestHost.ProtocolAsync("167540");

        EditOutcome outcome = await _pipeline.Protocols.EditAsync(wrong.Id, wrong.Version, Lezano, null, Station, CancellationToken.None);
        await _pipeline.CrossAsync();

        Protocol corrected = await PipelineTestHost.ProtocolAsync(Lezano);
        Assert.That(assignedWithTheWrongNumber, Is.Zero);
        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(corrected.OriginalNumber, Is.EqualTo("167540"), "El original queda (D6).");
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.EqualTo(2));
    }

    [Test]
    public async Task Scenario10_PdfProtocolRenamed_UndoesAutomaticAssignmentsAndKeepsManualOnes()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendAsync(ScenarioMessages.RoutineMock(), ScenarioMessages.RoutineMessageCount);
        await _pipeline.SendAsync(TestPaths.ReadMock("06_apellido_no_coincide.bin"), 1);
        await _pipeline.CrossAsync();
        const long surnameMismatch = 13;
        await _pipeline.Assignments.AssignResultAsync(surnameMismatch, null, Lezano, Station, CancellationToken.None);
        Protocol protocol = await PipelineTestHost.ProtocolAsync(Lezano);

        await _pipeline.Protocols.EditAsync(protocol.Id, protocol.Version, "167599", null, Station, CancellationToken.None);
        await _pipeline.CrossAsync();

        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.EqualTo(1), "Solo queda la manual.");
        Assert.That(await PipelineTestHost.CurrentAssignmentAsync(surnameMismatch), Is.Not.Null);
        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty, "Los demás vuelven a esperar a su protocolo.");
        Assert.That((await PipelineTestHost.DeterminationAsync("167599", "174")).State, Is.EqualTo(DeterminationState.Received));
    }

    [Test]
    public async Task AssignFromTheSuggestion_ResolvesTheCaseAsManual()
    {
        // Escenario 3, siguiente paso: el operador elige el protocolo sugerido.
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        byte[] urea = MessageEditor.WithField(ScenarioMessages.RoutineMockMessages()[ScenarioMessages.UreaMessageIndex], "PID", 5, "167542 LEZANO");
        await _pipeline.SendAsync(urea, 1);
        _pipeline.Clock.Advance(TimeSpan.FromHours(2));
        await _pipeline.CrossAsync();
        ReviewCase notFound = (await _pipeline.OpenCasesAsync()).Single();

        EditOutcome outcome = await _pipeline.Assignments.AssignResultAsync(Glucose, null, Lezano, Station, CancellationToken.None);
        await _pipeline.CrossAsync();

        ResultAssignment? assignment = await PipelineTestHost.CurrentAssignmentAsync(Glucose);
        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(assignment?.Origin, Is.EqualTo(AssignmentOrigin.Manual));
        Assert.That(assignment?.Rule, Is.EqualTo(CrossRules.ManualRule));
        Assert.That((await PipelineTestHost.CaseAsync(notFound.Id)).Status, Is.EqualTo(ReviewCaseStatus.Resolved));
        Assert.That((await PipelineTestHost.DeterminationAsync(Lezano, "902")).State, Is.EqualTo(DeterminationState.Received));
    }

    [Test]
    public async Task SurnameMismatch_TheOperatorAssignsAnyway()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendAsync(TestPaths.ReadMock("06_apellido_no_coincide.bin"), 1);
        await _pipeline.CrossAsync();

        EditOutcome outcome = await _pipeline.Assignments.AssignResultAsync(1, null, Lezano, Station, CancellationToken.None);

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty);
        Assert.That((await PipelineTestHost.DeterminationAsync(Lezano, "174")).State, Is.EqualTo(DeterminationState.Received));
    }

    [Test]
    public async Task SeveralProtocols_TheOperatorAssignsToThePreselected()
    {
        MockProtocol protocol167604 = ExampleProtocols.Gimenez167662 with { Number = "167604", Patient = "PEREZ JUAN", Studies = [new MockStudy("192", "CREATININA")] };
        MockProtocol protocol167605 = protocol167604 with { Number = "167605", Studies = [new MockStudy("412", "GLUCOSA")] };
        await _pipeline.DropPdfAsync(protocol167604);
        await _pipeline.DropPdfAsync(protocol167605);
        await _pipeline.SendAsync(TestPaths.ReadMock("05_varios_protocolos.bin"), 1);
        await _pipeline.CrossAsync();

        EditOutcome outcome = await _pipeline.Assignments.AssignResultAsync(1, null, "167605", Station, CancellationToken.None);

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty);
        Assert.That((await PipelineTestHost.DeterminationAsync("167605", "412")).State, Is.EqualTo(DeterminationState.Received));
    }

    [Test]
    public async Task AssigningATestTheProtocolDoesNotRequest_IsRejected()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.DropPdfAsync(ExampleProtocols.Gimenez167662);
        await _pipeline.SendAsync(TestPaths.ReadMock("06_apellido_no_coincide.bin"), 1);
        await _pipeline.CrossAsync();

        EditOutcome outcome = await _pipeline.Assignments.AssignResultAsync(1, null, "167662", Station, CancellationToken.None);

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Rejected));
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.Zero);
    }

    [Test]
    public async Task AssignTheWholeSample_ReportsWhatTheProtocolDoesNotRequest()
    {
        // El PID-5 empieza con el apellido (R20): la muestra va a revisión. El operador la asigna entera a 167541.
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        List<byte[]> messages = ScenarioMessages.RoutineMockMessages()
            .Select(message => MessageEditor.WithField(message, "PID", 5, "LEZANO 167541"))
            .ToList();
        messages.Add(LactateInTheSameSample("LEZANO 167541"));
        await _pipeline.SendMessagesAsync(messages);
        await _pipeline.CrossAsync();
        long sampleId = await PipelineTestHost.SampleIdOfAsync(Glucose);

        SampleAssignmentOutcome outcome = await _pipeline.Assignments.AssignSampleAsync(sampleId, Lezano, Station, CancellationToken.None);

        ReviewCase remaining = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(outcome.Outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(outcome.Lines.Count(line => line.Result == SampleAssignmentResult.Assigned), Is.EqualTo(12));
        Assert.That(outcome.Lines.Single(line => line.Result == SampleAssignmentResult.NotAssigned).TestCode, Is.EqualTo("592"));
        Assert.That(remaining.Type, Is.EqualTo(nameof(ReviewCaseType.TestNotRequested)), "El caso de la muestra quedó resuelto.");
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.EqualTo(12));
    }

    [Test]
    public async Task Unassign_GoesToUnassignedAndTheCrossDoesNotAssignItAgain()
    {
        await SendRoutineWithPdfAsync();
        ResultAssignment glucose = (await PipelineTestHost.CurrentAssignmentAsync(Glucose))!;

        EditOutcome outcome = await _pipeline.Assignments.UnassignAsync(Glucose, glucose.Id, "Muestra hemolizada", Station, CancellationToken.None);
        await _pipeline.CrossAsync();

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(await PipelineTestHost.CurrentAssignmentAsync(Glucose), Is.Null);
        Assert.That((await _pipeline.OpenCasesAsync()).Single().Type, Is.EqualTo(nameof(ReviewCaseType.UnassignedByOperator)));
        Assert.That((await PipelineTestHost.DeterminationAsync(Lezano, "412")).State, Is.EqualTo(DeterminationState.Pending));
    }

    [Test]
    public async Task Unassign_WithAnOldAssignment_GetsAConflict()
    {
        await SendRoutineWithPdfAsync();
        ResultAssignment glucose = (await PipelineTestHost.CurrentAssignmentAsync(Glucose))!;
        await _pipeline.Assignments.UnassignAsync(Glucose, glucose.Id, null, Station, CancellationToken.None);

        EditOutcome second = await _pipeline.Assignments.UnassignAsync(Glucose, glucose.Id, null, Station, CancellationToken.None);

        Assert.That(second.Status, Is.EqualTo(EditStatus.Conflict));
    }

    [Test]
    public async Task Reassign_ToAnotherProtocol_EndsThePreviousAssignment()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Gimenez167662);
        await SendRoutineWithPdfAsync();
        ResultAssignment urea = (await PipelineTestHost.CurrentAssignmentAsync(Urea))!;

        EditOutcome outcome = await _pipeline.Assignments.AssignResultAsync(Urea, urea.Id, "167662", Station, CancellationToken.None);

        ResultAssignment? now = await PipelineTestHost.CurrentAssignmentAsync(Urea);
        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That(now?.ProtocolDeterminationId, Is.EqualTo((await PipelineTestHost.DeterminationAsync("167662", "902")).Id));
        Assert.That((await PipelineTestHost.DeterminationAsync(Lezano, "902")).State, Is.EqualTo(DeterminationState.Pending));
    }

    [Test]
    public async Task Discard_TheResultIsNotCrossedAgainEvenIfItsProtocolAppears()
    {
        byte[] urea = MessageEditor.WithField(ScenarioMessages.RoutineMockMessages()[ScenarioMessages.UreaMessageIndex], "PID", 5, "167542 LEZANO");
        await _pipeline.SendAsync(urea, 1);
        _pipeline.Clock.Advance(TimeSpan.FromHours(2));
        await _pipeline.CrossAsync();
        ReviewCase notFound = (await _pipeline.OpenCasesAsync()).Single();

        EditOutcome outcome = await _pipeline.Assignments.DiscardCaseAsync(notFound.Id, notFound.Version, "Muestra de prueba", Station, CancellationToken.None);
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541 with { Number = "167542" });
        await _pipeline.CrossAsync();

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied));
        Assert.That((await PipelineTestHost.CaseAsync(notFound.Id)).Status, Is.EqualTo(ReviewCaseStatus.Discarded));
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.Zero);
    }

    [Test]
    public async Task Discard_WithoutAReason_IsRejected()
    {
        await _pipeline.SendAsync(TestPaths.ReadMock("06_apellido_no_coincide.bin"), 1);
        _pipeline.Clock.Advance(TimeSpan.FromHours(2));
        await _pipeline.CrossAsync();
        ReviewCase notFound = (await _pipeline.OpenCasesAsync()).Single();

        EditOutcome outcome = await _pipeline.Assignments.DiscardCaseAsync(notFound.Id, notFound.Version, " ", Station, CancellationToken.None);

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Rejected));
    }

    [Test]
    public async Task ManualProtocol_WithAnExistingNumber_IsRejected()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.CrossAsync();

        EditOutcome outcome = await _pipeline.Protocols.CreateManualAsync(
            new ManualProtocolRequest(Lezano, ExampleProtocols.Today, LezanoPatient, [new RequestedPractice("412", "GLUCOSA")]), Station, CancellationToken.None);

        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Rejected));
    }

    [Test]
    public async Task PdfOfAManualProtocol_OpensACaseAndChangesNothing()
    {
        await CreateManualProtocolAsync(Lezano, ("412", "GLUCOSA"));

        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.CrossAsync();

        Assert.That((await _pipeline.OpenCasesAsync()).Single().Type, Is.EqualTo(nameof(ReviewCaseType.ProtocolReprintedWithChanges)));
        Assert.That(await _pipeline.DeterminationsAsync(Lezano), Has.Count.EqualTo(1), "El protocolo no se cambió.");
    }

    [Test]
    public async Task EditProtocol_WithAnOldVersion_GetsAConflict()
    {
        await CreateManualProtocolAsync("167700", ("412", "GLUCOSA"));
        Protocol seen = await PipelineTestHost.ProtocolAsync("167700");
        await _pipeline.Protocols.EditAsync(seen.Id, seen.Version, null, LezanoPatient with { AgeText = "76" }, Station, CancellationToken.None);

        EditOutcome second = await _pipeline.Protocols.EditAsync(seen.Id, seen.Version, "167701", null, Station, CancellationToken.None);

        Assert.That(second.Status, Is.EqualTo(EditStatus.Conflict));
        Assert.That((await PipelineTestHost.ProtocolAsync("167700")).Number, Is.EqualTo("167700"));
    }

    [Test]
    public async Task OperatorActions_LeaveTheirAuditEvents()
    {
        await SendRoutineWithPdfAsync();
        ResultAssignment glucose = (await PipelineTestHost.CurrentAssignmentAsync(Glucose))!;
        await _pipeline.Assignments.UnassignAsync(Glucose, glucose.Id, null, Station, CancellationToken.None);
        await _pipeline.Assignments.AssignResultAsync(Glucose, null, Lezano, Station, CancellationToken.None);

        await CreateManualProtocolAsync("167700", ("412", "GLUCOSA"));

        Assert.That(await PipelineTestHost.AuditActionsAsync(), Is.EqualTo(new[] { "Unassign", "AssignManually", "CreateManualProtocol" }));
    }

    private async Task SendRoutineWithPdfAsync()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendAsync(ScenarioMessages.RoutineMock(), ScenarioMessages.RoutineMessageCount);
        await _pipeline.CrossAsync();
    }

    private async Task CreateManualProtocolAsync(string number, params (string Code, string Name)[] practices)
    {
        List<RequestedPractice> requested = practices.Select(practice => new RequestedPractice(practice.Code, practice.Name)).ToList();
        var request = new ManualProtocolRequest(number, ExampleProtocols.Today, LezanoPatient, requested);

        EditOutcome outcome = await _pipeline.Protocols.CreateManualAsync(request, Station, CancellationToken.None);
        Assert.That(outcome.Status, Is.EqualTo(EditStatus.Applied), outcome.Message);
    }

    /// <summary>El lactato del mock 02 (que 167541 no pide) en la misma muestra que el mock 01 (OBR-3 y OBR-7 iguales).</summary>
    private static byte[] LactateInTheSameSample(string identification)
    {
        const string RoutineSampleNumber = "21";
        const string RoutineSampleTime = "20261130073000";

        byte[] lactate = FramedMessageReader.SplitIntoMessages(TestPaths.ReadMock("02_167662_rutina_urgente.bin"))[LactateMessageIndex];
        lactate = MessageEditor.WithField(lactate, "PID", 5, identification);
        lactate = MessageEditor.WithField(lactate, "OBR", 3, RoutineSampleNumber);
        lactate = MessageEditor.WithField(lactate, "OBR", 7, RoutineSampleTime);
        return lactate;
    }
}
