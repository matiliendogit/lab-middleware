using System.Text.Json;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Persistence.Entities;

namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// Escenarios de doc 08 §2.3 que cubre H8c: sugerencias de protocolo, apellido que no coincide y criterios de las
/// calculadas por el equipo. Los mensajes de lípidos y calcio se arman desde un mensaje del mock 01.
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class SuggestionScenarioTests
{
    private const string LipidsProtocolNumber = "167700";
    private const int UreaMessageIndex = 1;

    /// <summary>Un protocolo inventado con TG, LDL, albúmina y calcio corregido.</summary>
    private static readonly MockProtocol LipidsProtocol = ExampleProtocols.Gimenez167662 with
    {
        Number = LipidsProtocolNumber,
        Patient = "PEREZ JUAN",
        Studies =
        [
            new MockStudy("876", "TRIGLICERIDOS"),
            new MockStudy("1040", "LDL"),
            new MockStudy("015", "ALB"),
            new MockStudy("1331", "Ca corregido"),
        ],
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
    public async Task Scenario03_OneDigitChanged_SuggestsTheRightProtocolFirst()
    {
        // 167542 no existe. 167541 (LEZANO, pide urea) y 167543 (otro paciente, pide urea) son parecidos.
        MockProtocol other = LipidsProtocol with { Number = "167543", Studies = [new MockStudy("902", "UREA")] };
        await _pipeline.DropPdfAsync(other);
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);
        byte[] urea = MessageEditor.WithField(RoutineMockMessages()[UreaMessageIndex], "PID", 5, "167542 LEZANO");

        await _pipeline.SendAsync(urea, 1);
        _pipeline.Clock.Advance(TimeSpan.FromHours(2));
        await _pipeline.CrossAsync();

        ReviewCase notFound = (await _pipeline.OpenCasesAsync()).Single();
        IReadOnlyList<ProtocolSuggestion> suggestions = ProposalOf(notFound).Suggestions!;
        Assert.That(notFound.Type, Is.EqualTo(nameof(ReviewCaseType.ProtocolNotFound)));
        Assert.That(suggestions.Select(s => s.Number), Is.EqualTo(new[] { "167541", "167543" }));
        Assert.That(suggestions[0].Reasons, Does.Contain(ProtocolSuggestions.SurnameMatchesReason));
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.Zero, "Las sugerencias nunca se aplican solas.");
    }

    [Test]
    public async Task Scenario04_SurnameDoesNotMatchThePdf_IsUnassignedWithTheProtocolProposed()
    {
        // Mock 06: PID-5 "167541 GOMEZ", pero el 167541 es de LEZANO (D24).
        await _pipeline.DropPdfAsync(ExampleProtocols.Lezano167541);

        await _pipeline.SendAsync(TestPaths.ReadMock("06_apellido_no_coincide.bin"), 1);
        await _pipeline.CrossAsync();

        ReviewCase mismatch = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(mismatch.Type, Is.EqualTo(nameof(ReviewCaseType.SurnameMismatch)));
        Assert.That(ProposalOf(mismatch).PreselectedProtocolNumber, Is.EqualTo("167541"));
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.Zero);
    }

    [TestCase("180", "100", TestName = "Scenario13_CalculatedLdlWithTriglycerides180_AsksForTheDirectLdl")]
    [TestCase("150", "100", TestName = "Scenario20_CalculatedLdlWithTriglycerides150_AsksForTheDirectLdl")]
    [TestCase("100", "70", TestName = "Scenario20_CalculatedLdlOf70_AsksForTheDirectLdl")]
    public async Task CalculatedLdlOutsideTheCriteria_IsAssignedInReview(string triglycerides, string ldl)
    {
        await _pipeline.DropPdfAsync(LipidsProtocol);

        await _pipeline.SendMessagesAsync([Triglycerides(triglycerides), CalculatedLdl(ldl)]);
        await _pipeline.CrossAsync();

        ReviewCase review = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(review.Type, Is.EqualTo(nameof(ReviewCaseType.LdlCriteriaNotMet)));
        Assert.That(await StateOfAsync("1040"), Is.EqualTo(DeterminationState.InReview));
        Assert.That(await _pipeline.CurrentAssignmentCountAsync(), Is.EqualTo(2), "D23: el valor del equipo se usa igual.");
    }

    [Test]
    public async Task CalculatedLdlInsideTheCriteria_IsAssignedWithoutCase()
    {
        await _pipeline.DropPdfAsync(LipidsProtocol);

        await _pipeline.SendMessagesAsync([Triglycerides("149"), CalculatedLdl("100")]);
        await _pipeline.CrossAsync();

        Assert.That(await _pipeline.OpenCasesAsync(), Is.Empty);
        Assert.That(await StateOfAsync("1040"), Is.EqualTo(DeterminationState.Received));
    }

    [Test]
    public async Task Scenario13_ThenTheDirectLdlArrives_IsADuplicateWithTheDirectPreselected()
    {
        // El duplicado reemplaza al caso del criterio: muestra los dos con la directa preseleccionada (doc 06 §6bis).
        await _pipeline.DropPdfAsync(LipidsProtocol);
        await _pipeline.SendMessagesAsync([Triglycerides("180"), CalculatedLdl("100")]);
        await _pipeline.CrossAsync();

        await _pipeline.SendAsync(LipidsMessage("1040", "LDL", "95", "mg/dL"), 1);
        await _pipeline.CrossAsync();

        ReviewCase duplicate = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(duplicate.Type, Is.EqualTo(nameof(ReviewCaseType.Duplicate)));
        Assert.That(ProposalOf(duplicate).ResultIds, Is.EqualTo(new long[] { 2, 3 }));
        Assert.That(ProposalOf(duplicate).PreselectedResultId, Is.EqualTo(3));
    }

    [Test]
    public async Task Scenario15_CorrectedCalciumWithAlbumin42_DoesNotApply()
    {
        await _pipeline.DropPdfAsync(LipidsProtocol);

        await _pipeline.SendMessagesAsync([LipidsMessage("015", "ALB", "4.2", "g/dL"), LipidsMessage("1331", "Ca corregido", "9.1", "mg/dL")]);
        await _pipeline.CrossAsync();

        ReviewCase review = (await _pipeline.OpenCasesAsync()).Single();
        Assert.That(review.Type, Is.EqualTo(nameof(ReviewCaseType.CorrectedCalciumNotApplicable)));
        Assert.That(await StateOfAsync("1331"), Is.EqualTo(DeterminationState.InReview));
    }

    private static byte[] Triglycerides(string value)
    {
        return LipidsMessage("876", "TG", value, "mg/dL");
    }

    private static byte[] CalculatedLdl(string value)
    {
        return LipidsMessage("10402", "LDLc", value, "mg/dL");
    }

    /// <summary>Un mensaje del mock 01 con otra prueba, para el protocolo de lípidos y en la misma muestra.</summary>
    private static byte[] LipidsMessage(string testCode, string testName, string value, string unit)
    {
        byte[] message = RoutineMockMessages()[UreaMessageIndex];
        message = MessageEditor.WithField(message, "PID", 5, LipidsProtocolNumber);
        message = MessageEditor.WithField(message, "OBR", 2, LipidsProtocolNumber);
        message = MessageEditor.WithField(message, "OBX", 3, testCode);
        message = MessageEditor.WithField(message, "OBX", 4, testName);
        message = MessageEditor.WithField(message, "OBX", 5, value);
        message = MessageEditor.WithField(message, "OBX", 6, unit);
        message = MessageEditor.WithField(message, "OBX", 13, value);
        return message;
    }

    private static List<byte[]> RoutineMockMessages()
    {
        return FramedMessageReader.SplitIntoMessages(TestPaths.ReadMock("01_167541_rutina.bin"));
    }

    private async Task<DeterminationState> StateOfAsync(string practiceCode)
    {
        List<DeterminationView> determinations = await _pipeline.DeterminationsAsync(LipidsProtocolNumber);
        return determinations.Single(d => d.PracticeCode == practiceCode).State;
    }

    /// <summary>La propuesta del caso, leída del JSON como la leerá la web (H10).</summary>
    private static CaseProposal ProposalOf(ReviewCase reviewCase)
    {
        return JsonSerializer.Deserialize<CaseProposal>(reviewCase.ProposalJson!, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }
}
