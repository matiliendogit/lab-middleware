using LabMiddleware.Instruments.Bs200e.Tests.TestData;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// Verifica los mensajes reales de datos-locales/bs200e (anexos A y B de la base).
/// Esos archivos no están en git: en una PC sin datos-locales/ estas pruebas se saltean.
/// </summary>
[TestFixture]
[Category("DatosLocales")]
public class LocalDataMessageTests
{
    private static readonly string[] AnnexAMessageFiles =
    [
        "anexoA_mensaje1.bin",
        "anexoA_mensaje2.bin",
        "anexoA_mensaje3.bin",
        "anexoA_mensaje4.bin",
    ];

    // Tamaños del anexo A, iguales a los del registro crudo del 28/11 (docs/11 §1.2).
    [TestCase("anexoA_mensaje1.bin", 297)]
    [TestCase("anexoA_mensaje2.bin", 289)]
    [TestCase("anexoA_mensaje3.bin", 297)]
    [TestCase("anexoA_mensaje4.bin", 295)]
    public void AnnexAMessage_HasExpectedSize(string fileName, int expectedSize)
    {
        byte[] message = ReadLocalBs200eFile(fileName);

        Assert.That(message, Has.Length.EqualTo(expectedSize));
    }

    [TestCaseSource(nameof(AnnexAMessageFiles))]
    public void AnnexAMessage_SegmentsHaveRealDeviceSeparatorCounts(string fileName)
    {
        byte[] message = ReadLocalBs200eFile(fileName);

        foreach (string segment in FramedMessageReader.GetSegments(message))
        {
            string segmentName = FramedMessageReader.GetSegmentName(segment);
            int expectedCount = RealDeviceShape.FieldSeparatorsBySegment[segmentName];
            int actualCount = FramedMessageReader.CountFieldSeparators(segment);

            Assert.That(actualCount, Is.EqualTo(expectedCount), $"Segmento {segmentName}");
        }
    }

    [Test]
    public void AnnexASession_IsTheFourMessagesConcatenated()
    {
        byte[] session = ReadLocalBs200eFile("anexoA_sesion_completa.bin");

        var expectedSession = new List<byte>();
        foreach (string fileName in AnnexAMessageFiles)
        {
            expectedSession.AddRange(ReadLocalBs200eFile(fileName));
        }

        Assert.That(session, Is.EqualTo(expectedSession));
    }

    [TestCase("anexoA_mensaje1.bin")]
    [TestCase("anexoA_mensaje2.bin")]
    [TestCase("anexoA_mensaje3.bin")]
    [TestCase("anexoA_mensaje4.bin")]
    [TestCase("anexoA_sesion_completa.bin")]
    [TestCase("anexoB_ack1.bin")]
    [TestCase("anexoB_ack2.bin")]
    [TestCase("anexoB_ack3.bin")]
    [TestCase("anexoB_ack4.bin")]
    [TestCase("control_20261105_reconstruido.bin")]
    public void LocalDataFile_HasNoLineFeed(string fileName)
    {
        byte[] data = ReadLocalBs200eFile(fileName);

        Assert.That(data, Has.None.EqualTo(FramedMessageReader.LineFeed));
    }

    // R13: el ACK sale completo, con su marco.
    [TestCase("anexoB_ack1.bin")]
    [TestCase("anexoB_ack2.bin")]
    [TestCase("anexoB_ack3.bin")]
    [TestCase("anexoB_ack4.bin")]
    public void AnnexBAck_StartsWithVerticalTabAndEndsWithFileSeparatorCarriageReturn(string fileName)
    {
        byte[] ack = ReadLocalBs200eFile(fileName);

        byte firstByte = ack[0];
        byte[] lastTwoBytes = ack[^2..];

        Assert.That(firstByte, Is.EqualTo(FramedMessageReader.VerticalTab), "Inicio del marco");
        Assert.That(lastTwoBytes, Is.EqualTo(new[] { FramedMessageReader.FileSeparator, FramedMessageReader.CarriageReturn }), "Fin del marco");
    }

    private static byte[] ReadLocalBs200eFile(string fileName)
    {
        string path = TestPaths.GetLocalDataFile(Path.Combine("bs200e", fileName));
        return File.ReadAllBytes(path);
    }
}
