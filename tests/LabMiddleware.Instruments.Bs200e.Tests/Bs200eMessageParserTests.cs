using System.Globalization;
using LabMiddleware.Application.Results;
using LabMiddleware.Instruments.Bs200e.Parsing;
using LabMiddleware.Instruments.Bs200e.Tests.TestData;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// Interpretación de los mensajes del BS-200E (doc 04 §4; doc 08 §2.1).
/// Cada prueba corre dos veces: con cultura invariante y con es-AR (R24, regla 4 de CLAUDE.md).
/// </summary>
[TestFixture("")]
[TestFixture("es-AR")]
public class Bs200eMessageParserTests
{
    private const string RoutineMock = "01_167541_rutina.bin";

    private static readonly string[] MockFiles =
    [
        "01_167541_rutina.bin",
        "02_167662_rutina_urgente.bin",
        "03_167541_dilucion.bin",
        "04_167662_variante_wiener.bin",
        "05_varios_protocolos.bin",
        "06_apellido_no_coincide.bin",
    ];

    private readonly CultureInfo _cultureForThisFixture;
    private CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public Bs200eMessageParserTests(string cultureName)
    {
        _cultureForThisFixture = CultureInfo.GetCultureInfo(cultureName);
    }

    [SetUp]
    public void UseCultureOfThisFixture()
    {
        _originalCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = _cultureForThisFixture;
    }

    [TearDown]
    public void RestoreOriginalCulture()
    {
        CultureInfo.CurrentCulture = _originalCulture;
    }

    // ---- Mocks sintéticos (corren en cualquier PC) ----

    [Test]
    public void Parse_RoutineMock_ReturnsTheTestCodesOfTheReadme()
    {
        string[] expectedCodes = ["412", "902", "192", "873", "874", "357", "1101", "1102", "1103", "174", "876", "420"];

        List<PatientResult> results = ParseAllResults(TestPaths.ReadMock(RoutineMock));

        Assert.That(results.Select(result => result.TestCode), Is.EqualTo(expectedCodes));
    }

    [Test]
    public void Parse_RoutineMock_ReadsSampleData()
    {
        PatientResult result = ParseSingleResult(FirstRoutineMessage());

        Assert.That(result.SampleIdentificationText, Is.EqualTo("167541 LEZANO"));
        Assert.That(result.SampleNumber, Is.EqualTo("21"));
        Assert.That(result.SampleType, Is.EqualTo("Suero"));
        Assert.That(result.IsUrgent, Is.False);
    }

    [Test]
    public void Parse_RoutineMock_ConvertsValueWithDecimalPoint()
    {
        PatientResult result = ParseSingleResult(FirstRoutineMessage());

        Assert.That(result.ValueText, Is.EqualTo("0.900000"));
        Assert.That(result.ValueDecimal, Is.EqualTo(0.9m));
    }

    [Test]
    public void Parse_UrgentMock_IsUrgent()
    {
        List<PatientResult> results = ParseAllResults(TestPaths.ReadMock("02_167662_rutina_urgente.bin"));

        Assert.That(results.Select(result => result.IsUrgent), Is.All.True);
    }

    [Test]
    public void Parse_DilutionMock_ConvertsValueWithDecimalPoint()
    {
        PatientResult result = ParseSingleResult(TestPaths.ReadMock("03_167541_dilucion.bin"));

        Assert.That(result.ValueDecimal, Is.EqualTo(0.246m));
    }

    [TestCaseSource(nameof(MockFiles))]
    public void Parse_AnyMock_HasNoIssues(string fileName)
    {
        List<PatientResult> results = ParseAllResults(TestPaths.ReadMock(fileName));

        Assert.That(results.SelectMany(result => result.Issues), Is.Empty);
    }

    [Test]
    public void Parse_ControlMessageFromBase_ReadsTheFieldsOfBaseSection7()
    {
        var expectedControl = new QualityControlResult
        {
            TestCode = "86",
            TestName = "ALB",
            ControlTimeText = "20261105072638",
            ControlName = "QUIANTINORM",
            Lot = "16M170",
            ExpirationText = "20270427000000",
            Level = "M",
            MeanText = "2.580000",
            Mean = 2.58m,
            StandardDeviationText = "0.130000",
            StandardDeviation = 0.13m,
            ResultText = "2.712779",
            Result = 2.712779m,
            Unit = "g/dL",
        };

        ParsedMessage parsed = Bs200eMessageParser.Parse(BaseDocumentMessages.ControlMessage);

        Assert.That(parsed, Is.TypeOf<QualityControlMessage>());
        Assert.That(((QualityControlMessage)parsed).Control, Is.EqualTo(expectedControl));
    }

    // ---- Mensajes que no se pueden interpretar ----

    [Test]
    public void Parse_UnknownResultType_IsUninterpretable()
    {
        byte[] message = MessageEditor.WithField(FirstRoutineMessage(), "MSH", 16, "5");

        AssertUninterpretable(message, UninterpretableReason.UnknownResultType);
    }

    [Test]
    public void Parse_MessageThatIsNotOruR01_IsUninterpretable()
    {
        byte[] message = MessageEditor.WithField(FirstRoutineMessage(), "MSH", 9, "ADT^A01");

        AssertUninterpretable(message, UninterpretableReason.NotAResultMessage);
    }

    [Test]
    public void Parse_PatientMessageWithoutObx_IsUninterpretable()
    {
        byte[] message = MessageEditor.WithoutSegment(FirstRoutineMessage(), "OBX");

        AssertUninterpretable(message, UninterpretableReason.PatientMessageWithoutResult);
    }

    [Test]
    public void Parse_ControlMessageWithoutObr_IsUninterpretable()
    {
        byte[] message = MessageEditor.WithoutSegment(BaseDocumentMessages.ControlMessage, "OBR");

        AssertUninterpretable(message, UninterpretableReason.QualityControlWithoutResult);
    }

    [Test]
    public void Parse_MessageWithoutMsh_IsUninterpretableWithoutHeader()
    {
        byte[] message = BaseDocumentMessages.Frame("PID|1||||167541");

        ParsedMessage parsed = Bs200eMessageParser.Parse(message);

        Assert.That(parsed, Is.EqualTo(new UninterpretableMessage(null, UninterpretableReason.MissingHeader)));
    }

    // ---- Estructura distinta de la observada ----

    [Test]
    public void Parse_TwoObx_ReturnsOneResultPerObx()
    {
        byte[] message = MessageEditor.WithSegmentRepeated(FirstRoutineMessage(), "OBX");

        List<PatientResult> results = ParseAllResults(message);

        Assert.That(results, Has.Count.EqualTo(2));
    }

    [Test]
    public void Parse_MessageWithoutPid_LeavesIdentificationEmpty()
    {
        byte[] message = MessageEditor.WithoutSegment(FirstRoutineMessage(), "PID");

        PatientResult result = ParseSingleResult(message);

        Assert.That(result.SampleIdentificationText, Is.Empty);
    }

    [Test]
    public void Parse_ObxCutAfterValue_LeavesTheMissingFieldsEmpty()
    {
        // R7: si falta un campo, se toma como vacío, sin error.
        byte[] message = MessageEditor.WithSegmentCutAfterField(FirstRoutineMessage(), "OBX", 5);

        PatientResult result = ParseSingleResult(message);

        Assert.That(result.ValueText, Is.EqualTo("0.900000"));
        Assert.That(result.Unit, Is.Empty);
        Assert.That(result.Flag, Is.Empty);
        Assert.That(result.ResultTimeText, Is.Empty);
    }

    // ---- Valores, horas y urgencia raros: se guardan y van a revisión ----

    [TestCase("<0.5")]
    [TestCase(">500")]
    [TestCase("")]
    [TestCase("32,643943")]
    [TestCase("1,234.5")]
    public void Parse_NumericValueThatIsNotANumber_KeepsTextAndReportsIssue(string value)
    {
        byte[] message = MessageEditor.WithField(FirstRoutineMessage(), "OBX", 5, value);

        PatientResult result = ParseSingleResult(message);

        Assert.That(result.ValueText, Is.EqualTo(value));
        Assert.That(result.ValueDecimal, Is.Null);
        Assert.That(result.Issues, Is.EqualTo(new[] { ParseIssue.ValueNotNumeric }));
    }

    [Test]
    public void Parse_TextValue_KeepsTextWithoutIssue()
    {
        byte[] message = MessageEditor.WithField(FirstRoutineMessage(), "OBX", 2, "ST");
        message = MessageEditor.WithField(message, "OBX", 5, "POSITIVO");

        PatientResult result = ParseSingleResult(message);

        Assert.That(result.ValueText, Is.EqualTo("POSITIVO"));
        Assert.That(result.Issues, Is.Empty);
    }

    [Test]
    public void Parse_UnknownValueType_ReportsIssue()
    {
        byte[] message = MessageEditor.WithField(FirstRoutineMessage(), "OBX", 2, "XX");

        PatientResult result = ParseSingleResult(message);

        Assert.That(result.Issues, Is.EqualTo(new[] { ParseIssue.UnknownValueType }));
    }

    [Test]
    public void Parse_InvalidSampleTime_IsNullAndReportsIssue()
    {
        byte[] message = MessageEditor.WithField(FirstRoutineMessage(), "OBR", 7, "20261130086000");

        PatientResult result = ParseSingleResult(message);

        Assert.That(result.SampleTime, Is.Null);
        Assert.That(result.Issues, Is.EqualTo(new[] { ParseIssue.InvalidSampleTime }));
    }

    [Test]
    public void Parse_InvalidMessageTime_IsNullAndReportsIssue()
    {
        byte[] message = MessageEditor.WithField(FirstRoutineMessage(), "MSH", 7, "20261130080063");

        var parsed = (PatientResultMessage)Bs200eMessageParser.Parse(message);

        Assert.That(parsed.MessageTime, Is.Null);
        Assert.That(parsed.Results.Single().Issues, Is.EqualTo(new[] { ParseIssue.InvalidMessageTime }));
    }

    [Test]
    public void Parse_UnexpectedUrgentValue_IsNotUrgentAndReportsIssue()
    {
        byte[] message = MessageEditor.WithField(FirstRoutineMessage(), "OBR", 5, "S");

        PatientResult result = ParseSingleResult(message);

        Assert.That(result.IsUrgent, Is.False);
        Assert.That(result.Issues, Is.EqualTo(new[] { ParseIssue.UnexpectedUrgentValue }));
    }

    // ---- Bytes reales (datos-locales) ----

    [Test]
    [Category("DatosLocales")]
    public void Parse_AnnexAMessage1_MatchesTheTableOfBaseSection6()
    {
        byte[] message = TestPaths.ReadLocalBs200eFile("anexoA_mensaje1.bin");

        var parsed = (PatientResultMessage)Bs200eMessageParser.Parse(message);
        PatientResult result = parsed.Results.Single();

        // Valores de la tabla de la base §6, que ya está en el repositorio.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(parsed.Header.SendingApplication, Is.EqualTo("Mindray"));
            Assert.That(parsed.Header.SendingFacility, Is.EqualTo("BS-200E"));
            Assert.That(parsed.Header.DeviceTimestampText, Is.EqualTo("20261128204704"));
            Assert.That(parsed.MessageTime, Is.EqualTo(new DateTime(2026, 11, 28, 20, 47, 4)));
            Assert.That(parsed.Header.MessageType, Is.EqualTo("ORU^R01"));
            Assert.That(parsed.Header.MessageControlId, Is.EqualTo("1"));
            Assert.That(parsed.Header.ResultType, Is.EqualTo("0"));
            Assert.That(result.SampleIdentificationText, Is.EqualTo("900001 xx"));
            Assert.That(result.BarcodeText, Is.EqualTo("900001 xx"));
            Assert.That(result.SampleNumber, Is.EqualTo("12"));
            Assert.That(result.IsUrgent, Is.False);
            Assert.That(result.SampleTimeText, Is.EqualTo("20261128202740"));
            Assert.That(result.SampleType, Is.EqualTo("Suero"));
            Assert.That(result.ValueType, Is.EqualTo("NM"));
            Assert.That(result.TestCode, Is.EqualTo("873"));
            Assert.That(result.TestName, Is.EqualTo("GOT"));
            Assert.That(result.ValueText, Is.EqualTo("32.643943"));
            Assert.That(result.ValueDecimal, Is.EqualTo(32.643943m));
            Assert.That(result.Unit, Is.EqualTo("U/L"));
            Assert.That(result.ReferenceRange, Is.EqualTo("-"));
            Assert.That(result.Flag, Is.EqualTo("Normal"));
            Assert.That(result.ResultStatus, Is.EqualTo("F"));
            Assert.That(result.OriginalResultText, Is.EqualTo(result.ValueText));
            Assert.That(result.ResultTimeText, Is.EqualTo(result.SampleTimeText));
            Assert.That(result.Issues, Is.Empty);
        }
    }

    // Mensajes 2 a 4: solo las reglas de la base §6. Sus valores no se escriben en el código (regla 11).
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [Category("DatosLocales")]
    public void Parse_AnnexAMessage_FollowsTheRulesOfBaseSection6(int messageNumber)
    {
        byte[] message = TestPaths.ReadLocalBs200eFile($"anexoA_mensaje{messageNumber}.bin");

        var parsed = (PatientResultMessage)Bs200eMessageParser.Parse(message);
        PatientResult result = parsed.Results.Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(parsed.Header.ResultType, Is.EqualTo("0"));
            Assert.That(ReadPid1(message), Is.EqualTo(parsed.Header.MessageControlId), "PID-1 = MSH-10");
            Assert.That(result.OriginalResultText, Is.EqualTo(result.ValueText), "OBX-13 = OBX-5");
            Assert.That(result.ResultTimeText, Is.EqualTo(result.SampleTimeText), "OBX-14 = OBR-7");
            Assert.That(result.ValueDecimal, Is.Not.Null);
            Assert.That(result.SampleTime, Is.Not.Null);
            Assert.That(result.Issues, Is.Empty);
        }
    }

    [Test]
    [Category("DatosLocales")]
    public void Parse_LocalControlMessage_EqualsTheControlOfBaseSection7()
    {
        byte[] localMessage = TestPaths.ReadLocalBs200eFile("control_20261105_reconstruido.bin");

        var local = (QualityControlMessage)Bs200eMessageParser.Parse(localMessage);
        var fromBase = (QualityControlMessage)Bs200eMessageParser.Parse(BaseDocumentMessages.ControlMessage);

        Assert.That(local.Control, Is.EqualTo(fromBase.Control));
    }

    // ---- Ayudas ----

    private static byte[] FirstRoutineMessage()
    {
        return FramedMessageReader.SplitIntoMessages(TestPaths.ReadMock(RoutineMock))[0];
    }

    private static PatientResult ParseSingleResult(byte[] message)
    {
        var parsed = (PatientResultMessage)Bs200eMessageParser.Parse(message);
        return parsed.Results.Single();
    }

    private static List<PatientResult> ParseAllResults(byte[] fileContent)
    {
        var results = new List<PatientResult>();
        foreach (byte[] message in FramedMessageReader.SplitIntoMessages(fileContent))
        {
            var parsed = (PatientResultMessage)Bs200eMessageParser.Parse(message);
            results.AddRange(parsed.Results);
        }

        return results;
    }

    private static void AssertUninterpretable(byte[] message, UninterpretableReason expectedReason)
    {
        ParsedMessage parsed = Bs200eMessageParser.Parse(message);

        Assert.That(parsed, Is.TypeOf<UninterpretableMessage>());
        Assert.That(((UninterpretableMessage)parsed).Reason, Is.EqualTo(expectedReason));
    }

    private static string ReadPid1(byte[] message)
    {
        string pid = FramedMessageReader.GetSegments(message).Single(segment => segment.StartsWith("PID|", StringComparison.Ordinal));
        return Hl7Segment.Parse(pid, '|').GetField(1);
    }
}
