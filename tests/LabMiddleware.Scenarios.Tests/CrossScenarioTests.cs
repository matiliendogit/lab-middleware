using System.Text.Json;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Persistence.Entities;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// Escenarios de cruce y asignación de doc 08 §2.3 que cubre H8b, con los mocks del BS-200E y los PDF mock, contra
/// PostgreSQL. El número de cada escenario va en el nombre de la prueba.
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class CrossScenarioTests
{
    private const int RoutineMockMessageCount = 12;
    private const int UreaMessageIndex = 1;

    private static readonly MockProtocol Protocol167604 = ExampleProtocols.Gimenez167662 with
    {
        Number = "167604",
        Patient = "PEREZ JUAN",
        Studies = [new MockStudy("192", "CREATININA")],
    };

    private static readonly MockProtocol Protocol167605 = Protocol167604 with
    {
        Number = "167605",
        Studies = [new MockStudy("412", "GLUCOSA")],
    };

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
    public async Task Scenario01_PdfBeforeTheResults_AssignsTheTwelveAutomatically()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.CrossAsync();

        await _pipeline.SendAsync(RoutineMock(), RoutineMockMessageCount);
        await _pipeline.CrossAsync();

        List<DeterminationView> determinations = await _pipeline.DeterminationsAsync("167541");
        Assert.That(determinations.Count(d => d.State == DeterminationState.Received && d.AssignedResults == 1), Is.EqualTo(12));
        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty);
    }

    [Test]
    public async Task Scenario02_ResultsBeforeThePdf_WaitAndThenAreAssigned()
    {
        await _pipeline.SendAsync(RoutineMock(), RoutineMockMessageCount);
        await _pipeline.CrossAsync();
        int assignedWhileWaiting = await _pipeline.CurrentAssignmentCountAsync();
        int casesWhileWaiting = (await _pipeline.OpenCasesAsync()).Count;

        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.CrossAsync();

        Assert.That(assignedWhileWaiting, Is.Zero);
        Assert.That(casesWhileWaiting, Is.Zero, "Esperar el protocolo no es un problema: no abre casos.");
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.EqualTo(12));
    }

    [Test]
    public async Task Scenario04And16_TwoSamplesOfTheSameProtocol_AreBothCrossedWithoutBlocking()
    {
        // D24: la glucosa va en otra muestra (OBR-3 = 30) del mismo protocolo. No hay duplicados.
        List<byte[]> messages = RoutineMockMessages();
        messages[0] = MessageEditor.WithField(messages[0], "OBR", 3, "30");
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);

        await _pipeline.SendMessagesAsync(messages);
        await _pipeline.CrossAsync();

        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.EqualTo(12));
        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty);
    }

    [Test]
    public async Task Scenario05AndD33_SameTestTwiceInTheSameSample_IsADuplicateWithoutPreselection()
    {
        // R18 y D33: puede ser una dilución automática del equipo; se conservan los dos y no se elige ninguno.
        byte[] urea = RoutineMockMessages()[UreaMessageIndex];
        byte[] ureaAgain = MessageEditor.WithField(urea, "MSH", 10, "99");
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);

        await _pipeline.SendMessagesAsync([urea, ureaAgain]);
        await _pipeline.CrossAsync();

        ReviewCase duplicate = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(duplicate.Type, Is.EqualTo(nameof(ReviewCaseType.Duplicate)));
        Assert.That(ProposalOf(duplicate).PreselectedResultId, Is.Null);
        Assert.That(await UreaStateAsync(), Is.EqualTo(DeterminationState.InReview));
    }

    [Test]
    public async Task ScenarioD33_ThenAManualDilutionArrives_IsPreselected()
    {
        // D33: después de los dos resultados sin marca, llega la muestra con DIL 1/5 (mock 03): se preselecciona esa.
        byte[] urea = RoutineMockMessages()[UreaMessageIndex];
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendMessagesAsync([urea, MessageEditor.WithField(urea, "MSH", 10, "99")]);
        await _pipeline.CrossAsync();

        await _pipeline.SendAsync(TestPaths.ReadMock("03_167541_dilucion.bin"), 1);
        await _pipeline.CrossAsync();

        ReviewCase duplicate = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(ProposalOf(duplicate).ResultIds, Is.EqualTo(new long[] { 1, 2, 3 }));
        Assert.That(ProposalOf(duplicate).PreselectedResultId, Is.EqualTo(3));
    }

    [Test]
    public async Task Scenario06_SameBytesAgain_IsAProbableRetransmissionNotADuplicate()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendAsync(RoutineMock(), RoutineMockMessageCount);
        await _pipeline.CrossAsync();

        await _pipeline.SendAsync(RoutineMock(), RoutineMockMessageCount);
        await _pipeline.CrossAsync();

        List<ReviewCase> cases = await _pipeline.OpenCasesAsync();
        Assert.That(cases, Has.Count.EqualTo(12));
        Assert.That(cases.Select(c => c.Type), Is.All.EqualTo(nameof(ReviewCaseType.RetransmissionProbable)));
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.EqualTo(12));
    }

    [Test]
    public async Task Scenario07_TestNotRequested_IsUnassigned()
    {
        // El lactato (592) con el PID-5 de 167541, que no lo pide.
        byte[] lactate = FramedMessageReader.SplitIntoMessages(TestPaths.ReadMock("02_167662_rutina_urgente.bin"))[3];
        byte[] lactateFor167541 = MessageEditor.WithField(lactate, "PID", 5, "167541 LEZANO");
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);

        await _pipeline.SendAsync(lactateFor167541, 1);
        await _pipeline.CrossAsync();

        ReviewCase unassigned = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(unassigned.Type, Is.EqualTo(nameof(ReviewCaseType.TestNotRequested)));
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.Zero);
    }

    [Test]
    public async Task Scenario12_InactiveVariant_IsUnassignedAndTheActiveOneIsAssigned()
    {
        // D22: Wiener activa (9021) y Biotécnica desactivada (902), solo en esta prueba.
        await PipelineTestHost.SetTestActiveAsync("902", isActive: false);
        try
        {
            await _pipeline.DropPdfAsync(ExampleProtocols.Gimenez167662);
            byte[] ureaBiotecnica = FramedMessageReader.SplitIntoMessages(TestPaths.ReadMock("02_167662_rutina_urgente.bin"))[1];

            await _pipeline.SendAsync(TestPaths.ReadMock("04_167662_variante_wiener.bin"), 1);
            await _pipeline.SendAsync(ureaBiotecnica, 1);
            await _pipeline.CrossAsync();

            ReviewCase unassigned = (await _pipeline.OpenCasesAsync()).Single();
            Assert.That(unassigned.Type, Is.EqualTo(nameof(ReviewCaseType.InactiveVariant)));
            Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.EqualTo(1));
        }
        finally
        {
            await PipelineTestHost.SetTestActiveAsync("902", isActive: true);
        }
    }

    [Test]
    public async Task Scenario17_SeveralProtocols_ProposesTheOnlyOneThatRequestsTheTest()
    {
        // Mock 05: PID-5 "167604/5 PEREZ" con glucosa. Solo 167605 la pide. Primero llega un solo PDF y después el
        // otro: el caso se vuelve a evaluar al llegar el segundo (R16).
        await _pipeline.SendAsync(TestPaths.ReadMock("05_varios_protocolos.bin"), 1);
        await _pipeline.DropPdfAsync(Protocol167604);
        await _pipeline.CrossAsync();
        CaseProposal proposalWithOnePdf = ProposalOf((await _pipeline.OpenCasesAsync()).Single());

        await _pipeline.DropPdfAsync(Protocol167605);
        await _pipeline.CrossAsync();

        ReviewCase several = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(proposalWithOnePdf.PreselectedProtocolNumber, Is.Null);
        Assert.That(several.Type, Is.EqualTo(nameof(ReviewCaseType.SeveralProtocols)));
        Assert.That(ProposalOf(several).PreselectedProtocolNumber, Is.EqualTo("167605"));
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.Zero, "D26: con varios protocolos nunca se asigna solo.");
    }

    [Test]
    public async Task Scenario18_DilutedSampleOfAnAssignedTest_IsADuplicateWithTheDilutionPreselected()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.SendAsync(RoutineMock(), RoutineMockMessageCount);
        await _pipeline.CrossAsync();

        await _pipeline.SendAsync(TestPaths.ReadMock("03_167541_dilucion.bin"), 1);
        await _pipeline.CrossAsync();

        ReviewCase duplicate = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(duplicate.Type, Is.EqualTo(nameof(ReviewCaseType.Duplicate)));
        Assert.That(ProposalOf(duplicate).PreselectedResultId, Is.EqualTo(13));
        Assert.That(await UreaStateAsync(), Is.EqualTo(DeterminationState.InReview));
    }

    [Test]
    public async Task ManualDilutionAlone_IsAssignedWithTheFactorToConfirm()
    {
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);

        await _pipeline.SendAsync(TestPaths.ReadMock("03_167541_dilucion.bin"), 1);
        await _pipeline.CrossAsync();

        Assert.That((await _pipeline.OpenCasesAsync()).Single().Type, Is.EqualTo(nameof(ReviewCaseType.DilutionToConfirm)));
        Assert.That(await UreaStateAsync(), Is.EqualTo(DeterminationState.InReview));
    }

    [TestCase("167541 dil 1:5", "DilutionWithoutFactor")]
    [TestCase("167541 DIL", "DilutionWithoutFactor")]
    [TestCase("167604 1/5", "UnrecognizedSlash")]
    [TestCase("PEREZ 167541", "NoProtocol")]
    public async Task Scenario19_IdentificationThatCannotBeUsedAlone_GoesToReview(string identification, string expectedIssue)
    {
        byte[] urea = MessageEditor.WithField(TestPaths.ReadMock("03_167541_dilucion.bin"), "PID", 5, identification);
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);

        await _pipeline.SendAsync(urea, 1);
        await _pipeline.CrossAsync();

        ReviewCase review = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(review.Type, Is.EqualTo(nameof(ReviewCaseType.IdentificationToReview)));
        Assert.That(review.Reason, Does.Contain(expectedIssue));
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.Zero);
    }

    [Test]
    public async Task Scenario19_DilutionWithoutSpaces_IsReadAndProposed()
    {
        // Decisión de MATI (02/12): DIL1/5 sin espacios vale igual.
        byte[] urea = MessageEditor.WithField(TestPaths.ReadMock("03_167541_dilucion.bin"), "PID", 5, "167541 DIL1/5");
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);

        await _pipeline.SendAsync(urea, 1);
        await _pipeline.CrossAsync();

        Assert.That((await _pipeline.OpenCasesAsync()).Single().Type, Is.EqualTo(nameof(ReviewCaseType.DilutionToConfirm)));
    }

    [Test]
    public async Task ProtocolMissingForTwoHours_IsUnassignedAndCrossedAgainWhenThePdfArrives()
    {
        // Decisión de MATI (03/12): a las 2 h pasa a "sin asignar"; si después llega el PDF, se vuelve a cruzar.
        await _pipeline.SendAsync(RoutineMock(), RoutineMockMessageCount);
        _pipeline.Clock.Advance(TimeSpan.FromHours(2));
        await _pipeline.CrossAsync();
        int unassignedAfterTwoHours = (await _pipeline.OpenCasesAsync()).Count(c => c.Type == nameof(ReviewCaseType.ProtocolNotFound));

        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        await _pipeline.CrossAsync();

        Assert.That(unassignedAfterTwoHours, Is.EqualTo(12));
        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty);
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.EqualTo(12));
    }

    [Test]
    public async Task UninterpretableMessage_OpensACase()
    {
        // Un ADT^A01 no se responde (R10), queda guardado y va a revisión.
        byte[] adt = MessageEditor.WithField(RoutineMockMessages()[0], "MSH", 9, "ADT^A01");

        await _pipeline.SendAsync(adt, expectedAcks: 0);
        await _pipeline.CrossAsync();

        Assert.That((await _pipeline.OpenCasesAsync()).Single().Type, Is.EqualTo(nameof(ReviewCaseType.UninterpretableMessage)));
    }

    [Test]
    [Category("DatosLocales")]
    public async Task RealCapturesWithTheExamplePdfs_AssignNothing()
    {
        // Doc 11, H8: los protocolos de las capturas de ReceptorLis no tienen PDF; nada se puede asignar por error.
        foreach (string fileName in new[] { "P 167541 LEZANO.pdf", "P 167662 GIMENEZ.pdf" })
        {
            await _pipeline.DropPdfAsync(fileName, File.ReadAllBytes(TestPaths.GetLocalDataFile(Path.Combine("pdf", fileName))));
        }

        foreach (string capture in Directory.GetFiles(TestPaths.GetLocalDataFile("capturas"), "crudo_*.bin"))
        {
            byte[] data = File.ReadAllBytes(capture);
            await _pipeline.SendAsync(data, FramedMessageReader.SplitIntoMessages(data).Count);
        }

        await _pipeline.CrossAsync();

        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.Zero);
    }

    /// <summary>La propuesta del caso, leída del JSON como la leerá la web (H10).</summary>
    private static CaseProposal ProposalOf(ReviewCase reviewCase)
    {
        return JsonSerializer.Deserialize<CaseProposal>(reviewCase.ProposalJson!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }

    private static byte[] RoutineMock()
    {
        return TestPaths.ReadMock("01_167541_rutina.bin");
    }

    private static List<byte[]> RoutineMockMessages()
    {
        return FramedMessageReader.SplitIntoMessages(RoutineMock());
    }

    private async Task<DeterminationState> UreaStateAsync()
    {
        List<DeterminationView> determinations = await _pipeline.DeterminationsAsync("167541");
        return determinations.Single(d => d.PracticeCode == "902").State;
    }
}
