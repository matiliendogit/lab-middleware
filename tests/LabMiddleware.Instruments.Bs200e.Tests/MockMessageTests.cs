using LabMiddleware.Instruments.Bs200e.Tests.TestData;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// Verifica que los mocks sintéticos de tests/mocks/bs200e tengan la misma estructura
/// que los mensajes reales del equipo (R38). Corren en cualquier PC.
/// </summary>
[TestFixture]
public class MockMessageTests
{
    private static readonly string[] MockFiles =
    [
        "01_167541_rutina.bin",
        "02_167662_rutina_urgente.bin",
        "03_167541_dilucion.bin",
        "04_167662_variante_wiener.bin",
        "05_varios_protocolos.bin",
        "06_apellido_no_coincide.bin",
    ];

    // Cantidades de la tabla de tests/mocks/README.md: una prueba por mensaje.
    [TestCase("01_167541_rutina.bin", 12)]
    [TestCase("02_167662_rutina_urgente.bin", 4)]
    [TestCase("03_167541_dilucion.bin", 1)]
    [TestCase("04_167662_variante_wiener.bin", 1)]
    [TestCase("05_varios_protocolos.bin", 1)]
    [TestCase("06_apellido_no_coincide.bin", 1)]
    public void Mock_HasExpectedMessageCount(string fileName, int expectedMessageCount)
    {
        byte[] data = ReadMock(fileName);

        List<byte[]> messages = FramedMessageReader.SplitIntoMessages(data);

        Assert.That(messages, Has.Count.EqualTo(expectedMessageCount));
    }

    [TestCaseSource(nameof(MockFiles))]
    public void Mock_HasNoBytesOutsideFrames(string fileName)
    {
        byte[] data = ReadMock(fileName);

        List<byte[]> messages = FramedMessageReader.SplitIntoMessages(data);
        int bytesInsideFrames = messages.Sum(message => message.Length);

        Assert.That(bytesInsideFrames, Is.EqualTo(data.Length), "Hay bytes fuera de marco o un marco sin cerrar.");
    }

    [TestCaseSource(nameof(MockFiles))]
    public void Mock_HasNoLineFeed(string fileName)
    {
        byte[] data = ReadMock(fileName);

        Assert.That(data, Has.None.EqualTo(FramedMessageReader.LineFeed));
    }

    [TestCaseSource(nameof(MockFiles))]
    public void Mock_EachMessageHasMshPidObrObx(string fileName)
    {
        byte[] data = ReadMock(fileName);

        List<byte[]> messages = FramedMessageReader.SplitIntoMessages(data);

        for (int index = 0; index < messages.Count; index++)
        {
            string[] segments = FramedMessageReader.GetSegments(messages[index]);
            string[] segmentNames = segments.Select(FramedMessageReader.GetSegmentName).ToArray();

            Assert.That(segmentNames, Is.EqualTo(RealDeviceShape.PatientSegmentNames), $"Mensaje {index + 1}");
        }
    }

    [TestCaseSource(nameof(MockFiles))]
    public void Mock_SegmentsHaveRealDeviceSeparatorCounts(string fileName)
    {
        byte[] data = ReadMock(fileName);

        List<byte[]> messages = FramedMessageReader.SplitIntoMessages(data);

        for (int index = 0; index < messages.Count; index++)
        {
            foreach (string segment in FramedMessageReader.GetSegments(messages[index]))
            {
                string segmentName = FramedMessageReader.GetSegmentName(segment);
                int expectedCount = RealDeviceShape.FieldSeparatorsBySegment[segmentName];
                int actualCount = FramedMessageReader.CountFieldSeparators(segment);

                Assert.That(actualCount, Is.EqualTo(expectedCount), $"Mensaje {index + 1}, segmento {segmentName}");
            }
        }
    }

    private static byte[] ReadMock(string fileName)
    {
        return File.ReadAllBytes(Path.Combine(TestPaths.MocksFolder, fileName));
    }
}
