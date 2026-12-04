using System.Text.Json;
using LabMiddleware.Application.Orders;
using LabMiddleware.Orders.Pdf.Reading;

namespace LabMiddleware.Orders.Pdf.Tests;

/// <summary>
/// Lectura de los PDF de protocolo del LIS (doc 05; doc 08 §2.4) con PDF mock generados en la prueba, y con
/// los 2 PDF de ejemplo del laboratorio cuando están en datos-locales/.
/// </summary>
[TestFixture]
public class ProtocolPdfReaderTests
{
    private const string LezanoFileName = "P 167541 LEZANO.pdf";
    private const string GimenezFileName = "P 167662 GIMENEZ.pdf";

    // ---- Los dos ejemplos, como mocks ----

    [Test]
    public void Read_Lezano167541Mock_GivesExactlyTheExpectedOrder()
    {
        ProtocolPdfReadResult result = Read(ExampleProtocols.Lezano167541, LezanoFileName);

        AssertSameOrder(result.Order, ExampleProtocols.Lezano167541.ExpectedOrder());
    }

    [Test]
    public void Read_Gimenez167662Mock_GivesExactlyTheExpectedOrder()
    {
        ProtocolPdfReadResult result = Read(ExampleProtocols.Gimenez167662, GimenezFileName);

        AssertSameOrder(result.Order, ExampleProtocols.Gimenez167662.ExpectedOrder());
    }

    [Test]
    public void Read_ExampleMocks_AreAcceptedWithoutWarnings()
    {
        ProtocolPdfReadResult lezano = Read(ExampleProtocols.Lezano167541, LezanoFileName);
        ProtocolPdfReadResult gimenez = Read(ExampleProtocols.Gimenez167662, GimenezFileName);

        Assert.That(lezano.IsAccepted && gimenez.IsAccepted, Is.True);
        Assert.That(lezano.Warnings.Concat(gimenez.Warnings), Is.Empty);
    }

    [Test]
    public void Read_CodesWithLeadingZero_KeepIt()
    {
        // Doc 05 §2.3: "05" y "001" son códigos distintos de "5" y "1".
        ProtocolPdfReadResult lezano = Read(ExampleProtocols.Lezano167541, LezanoFileName);
        ProtocolPdfReadResult gimenez = Read(ExampleProtocols.Gimenez167662, GimenezFileName);

        Assert.That(Codes(lezano), Does.Contain("001"));
        Assert.That(Codes(gimenez), Does.Contain("05"));
    }

    [Test]
    public void Read_HepatogramWithItemsInTwoColumns_KeepsTheSixPrintedItems()
    {
        ProtocolPdfReadResult result = Read(ExampleProtocols.Lezano167541, LezanoFileName);

        OrderedPractice hepatogram = result.Order!.Practices.Single(practice => practice.Code == "481");
        Assert.That(hepatogram.PrintedItems, Is.EqualTo(new[] { "GOT", "BIL T", "GPT", "BIL D", "FAL", "BIL I" }));
    }

    [Test]
    public void Read_FreeTextThatNamesStudies_IsNotReadAsAStudy()
    {
        // Doc 05 §2.2: el renglón libre de 167541 dice "COLESTEROL", pero no es un pedido.
        ProtocolPdfReadResult result = Read(ExampleProtocols.Lezano167541, LezanoFileName);

        Assert.That(result.Order!.FreeTextLines, Is.EqualTo(new[] { "MARTES/ TOMA SERVAL, COLESTEROL Y PROSTATA" }));
        Assert.That(Codes(result).Count(code => code == "174"), Is.EqualTo(1));
    }

    [Test]
    public void Read_LongPatientName_ShiftsTheRightColumnButReadsTheSameFields()
    {
        // Doc 05 §2.2: la columna derecha se corre según el largo del texto de la izquierda.
        MockProtocol longName = ExampleProtocols.Gimenez167662 with { Patient = "GIMENEZ DE LA SANTISIMA TRINIDAD NORA DELIA" };

        ProtocolPdfReadResult result = Read(longName, GimenezFileName);

        AssertSameOrder(result.Order, longName.ExpectedOrder());
    }

    [Test]
    public void Read_WithoutFreeText_HasNoFreeTextLines()
    {
        MockProtocol withoutFreeText = ExampleProtocols.Gimenez167662 with { FreeTextLines = [] };

        ProtocolPdfReadResult result = Read(withoutFreeText, GimenezFileName);

        Assert.That(result.IsAccepted, Is.True);
        Assert.That(result.Order!.FreeTextLines, Is.Empty);
    }

    [Test]
    public void Read_FreeTextOfTwoLines_KeepsBoth()
    {
        MockProtocol twoLines = ExampleProtocols.Gimenez167662 with { FreeTextLines = ["UTI C5", "AYUNO 12 HS"] };

        ProtocolPdfReadResult result = Read(twoLines, GimenezFileName);

        Assert.That(result.Order!.FreeTextLines, Is.EqualTo(new[] { "UTI C5", "AYUNO 12 HS" }));
    }

    [Test]
    public void Read_TwoPages_ReadsEveryStudyAndWarns()
    {
        MockProtocol twoPages = ExampleProtocols.Lezano167541 with { SecondPageFromStudy = 6 };

        ProtocolPdfReadResult result = Read(twoPages, LezanoFileName);

        AssertSameOrder(result.Order, twoPages.ExpectedOrder());
        Assert.That(result.Warnings, Is.EqualTo(new[] { PdfWarning.MultiplePages }));
    }

    [Test]
    public void Read_NeverKeepsTheNationalIdNorTheBalance()
    {
        // Decisión de MATI (03/12): el DNI y el saldo no se guardan nunca.
        ProtocolPdfReadResult result = Read(ExampleProtocols.Lezano167541, LezanoFileName);

        string order = JsonSerializer.Serialize(result.Order);
        Assert.That(order, Does.Not.Contain(ExampleProtocols.FakeNationalId));
        Assert.That(order, Does.Not.Contain(ExampleProtocols.FakeBalance));
    }

    [Test]
    [SetCulture("es-AR")]
    public void Read_InSpanishCulture_ReadsTheSameDate()
    {
        ProtocolPdfReadResult result = Read(ExampleProtocols.Lezano167541, LezanoFileName);

        Assert.That(result.Order!.Date, Is.EqualTo(new DateOnly(2026, 11, 26)));
    }

    [TestCase("1/9/2026", 2026, 9, 1)]
    [TestCase("01/09/2026", 2026, 9, 1)]
    [TestCase("1/12/2026", 2026, 12, 1)]
    public void Read_DateWithOrWithoutLeadingZeros_IsAccepted(string printedDate, int year, int month, int day)
    {
        // La hora del encabezado viene sin cero adelante (7:23AM): la fecha podría venir igual.
        MockProtocol protocol = ExampleProtocols.Gimenez167662 with { Date = printedDate };

        ProtocolPdfReadResult result = ProtocolPdfReader.Read(
            MockProtocolPdf.Render(protocol), GimenezFileName, new DateOnly(2026, 12, 3), ProtocolNumberLength.Default);

        Assert.That(result.Order?.Date, Is.EqualTo(new DateOnly(year, month, day)));
    }

    // ---- Validación estricta (doc 05 §4) ----

    private static IEnumerable<TestCaseData> InvalidProtocols()
    {
        MockProtocol valid = ExampleProtocols.Gimenez167662;
        yield return new TestCaseData(valid with { Number = string.Empty }, PdfRejectionReason.MissingProtocolNumber).SetName("Read_WithoutNumber_IsRejected");
        yield return new TestCaseData(valid with { Number = "16766A" }, PdfRejectionReason.InvalidProtocolNumber).SetName("Read_NumberWithALetter_IsRejected");
        yield return new TestCaseData(valid with { Number = "167" }, PdfRejectionReason.InvalidProtocolNumber).SetName("Read_NumberOfThreeDigits_IsRejected");
        yield return new TestCaseData(valid with { Number = "123456789" }, PdfRejectionReason.InvalidProtocolNumber).SetName("Read_NumberOfNineDigits_IsRejected");
        yield return new TestCaseData(valid with { Date = string.Empty }, PdfRejectionReason.MissingDate).SetName("Read_WithoutDate_IsRejected");
        yield return new TestCaseData(valid with { Date = "31/02/2026" }, PdfRejectionReason.InvalidDate).SetName("Read_ImpossibleDate_IsRejected");
        yield return new TestCaseData(valid with { Date = "2026-11-30" }, PdfRejectionReason.InvalidDate).SetName("Read_DateInAnotherFormat_IsRejected");
        yield return new TestCaseData(valid with { Date = "04/12/2026" }, PdfRejectionReason.FutureDate).SetName("Read_FutureDate_IsRejected");
        yield return new TestCaseData(valid with { Patient = string.Empty }, PdfRejectionReason.MissingPatient).SetName("Read_WithoutPatient_IsRejected");
        yield return new TestCaseData(valid with { Studies = [] }, PdfRejectionReason.NoStudies).SetName("Read_WithoutStudies_IsRejected");
    }

    [TestCaseSource(nameof(InvalidProtocols))]
    public void Read_InvalidProtocol_IsRejectedWithItsReasonAndWithoutOrder(MockProtocol protocol, PdfRejectionReason expectedReason)
    {
        ProtocolPdfReadResult result = Read(protocol, GimenezFileName);

        Assert.That(result.IsAccepted, Is.False);
        Assert.That(result.RejectionReasons, Is.EqualTo(new[] { expectedReason }));
        Assert.That(result.Order, Is.Null);
    }

    [Test]
    public void Read_BytesThatAreNotAPdf_AreRejectedAsUnreadable()
    {
        byte[] notAPdf = System.Text.Encoding.ASCII.GetBytes("esto no es un PDF");

        ProtocolPdfReadResult result = ProtocolPdfReader.Read(notAPdf, "basura.pdf", ExampleProtocols.Today, ProtocolNumberLength.Default);

        Assert.That(result.RejectionReasons, Is.EqualTo(new[] { PdfRejectionReason.Unreadable }));
        Assert.That(result.ErrorDetail, Is.Not.Empty);
    }

    // ---- Nombre del archivo (doc 05 §4): solo un aviso ----

    [TestCase("P 167662 GIMENEZ.pdf", false)]
    [TestCase("GIMENEZ NORA DELIA 167662.pdf", false)]
    [TestCase("GIMENEZ.pdf", false)]
    [TestCase("P 167663 GIMENEZ.pdf", true)]
    public void Read_FileName_WarnsOnlyIfItHasAnotherNumber(string fileName, bool expectedWarning)
    {
        ProtocolPdfReadResult result = Read(ExampleProtocols.Gimenez167662, fileName);

        Assert.That(result.IsAccepted, Is.True);
        Assert.That(result.Warnings.Contains(PdfWarning.FileNameNumberMismatch), Is.EqualTo(expectedWarning));
    }

    // ---- Los 2 PDF de ejemplo del laboratorio (datos-locales/pdf) ----

    [TestCase(LezanoFileName)]
    [TestCase(GimenezFileName)]
    [Category("DatosLocales")]
    public void Read_ExamplePdfOfTheLaboratory_GivesTheSameOrderAsItsMock(string fileName)
    {
        byte[] pdf = File.ReadAllBytes(TestPaths.GetLocalDataFile(Path.Combine("pdf", fileName)));
        MockProtocol mock = fileName == LezanoFileName ? ExampleProtocols.Lezano167541 : ExampleProtocols.Gimenez167662;

        ProtocolPdfReadResult result = ProtocolPdfReader.Read(pdf, fileName, ExampleProtocols.Today, ProtocolNumberLength.Default);

        Assert.That(result.Warnings, Is.Empty);
        AssertSameOrder(result.Order, mock.ExpectedOrder());
    }

    private static ProtocolPdfReadResult Read(MockProtocol protocol, string fileName)
    {
        byte[] pdf = MockProtocolPdf.Render(protocol);
        return ProtocolPdfReader.Read(pdf, fileName, ExampleProtocols.Today, ProtocolNumberLength.Default);
    }

    /// <summary>Compara como JSON: así el mensaje muestra qué campo no coincide.</summary>
    private static void AssertSameOrder(ProtocolOrder? actual, ProtocolOrder expected)
    {
        Assert.That(actual, Is.Not.Null, "El PDF se rechazó.");
        Assert.That(JsonSerializer.Serialize(actual), Is.EqualTo(JsonSerializer.Serialize(expected)));
    }

    private static List<string> Codes(ProtocolPdfReadResult result)
    {
        return result.Order!.Practices.Select(practice => practice.Code).ToList();
    }
}
