using System.Text;
using Bs200eSim;

namespace Bs200eSim.Tests;

/// <summary>
/// La anonimización cambia solo PID-5 y OBR-2, con textos del mismo largo (doc 11 §1.3).
/// </summary>
[TestFixture]
public class AnonymizerTests
{
    private const string RoutineMock = "01_167541_rutina.bin";
    private const string UrgentMock = "02_167662_rutina_urgente.bin";

    [Test]
    public void Anonymize_RoutineMock_KeepsTheSizeOfEveryMessage()
    {
        byte[] original = TestPaths.ReadMock(RoutineMock);

        byte[] anonymized = new Anonymizer().Anonymize(original);

        IEnumerable<int> originalSizes = FramedMessageReader.SplitIntoMessages(original).Select(message => message.Length);
        IEnumerable<int> anonymizedSizes = FramedMessageReader.SplitIntoMessages(anonymized).Select(message => message.Length);
        Assert.That(anonymizedSizes, Is.EqualTo(originalSizes));
    }

    [Test]
    public void Anonymize_RoutineMock_KeepsTheSeparatorsOfTheRealDevice()
    {
        byte[] anonymized = new Anonymizer().Anonymize(TestPaths.ReadMock(RoutineMock));

        foreach (byte[] message in FramedMessageReader.SplitIntoMessages(anonymized))
        {
            foreach (string segment in FramedMessageReader.GetSegments(message))
            {
                string name = FramedMessageReader.GetSegmentName(segment);
                Assert.That(FramedMessageReader.CountFieldSeparators(segment), Is.EqualTo(RealDeviceShape.FieldSeparatorsBySegment[name]), name);
            }
        }
    }

    [Test]
    public void Anonymize_RoutineMock_ChangesOnlyPid5AndObr2()
    {
        byte[] original = TestPaths.ReadMock(RoutineMock);

        byte[] anonymized = new Anonymizer().Anonymize(original);

        List<string> changedFields = FindChangedFields(original, anonymized).Distinct().ToList();
        Assert.That(changedFields, Is.EquivalentTo(new[] { "PID-5", "OBR-2" }));
    }

    [Test]
    public void Anonymize_Pid5_StartsWith900001AndKeepsItsLength()
    {
        byte[] anonymized = new Anonymizer().Anonymize(TestPaths.ReadMock(RoutineMock));

        string pid5 = ReadField(FramedMessageReader.SplitIntoMessages(anonymized)[0], "PID", 5);

        Assert.That(pid5, Is.EqualTo("900001xxxxxxx"));
        Assert.That(pid5, Has.Length.EqualTo("167541 LEZANO".Length));
    }

    [Test]
    public void Anonymize_SameIdentification_GetsTheSameReplacement()
    {
        byte[] anonymized = new Anonymizer().Anonymize(TestPaths.ReadMock(RoutineMock));

        List<string> pid5Values = FramedMessageReader.SplitIntoMessages(anonymized)
            .Select(message => ReadField(message, "PID", 5))
            .Distinct()
            .ToList();

        Assert.That(pid5Values, Has.Count.EqualTo(1));
    }

    [Test]
    public void Anonymize_DifferentIdentifications_GetDifferentReplacements()
    {
        byte[] twoPatients = [.. TestPaths.ReadMock(RoutineMock), .. TestPaths.ReadMock(UrgentMock)];

        byte[] anonymized = new Anonymizer().Anonymize(twoPatients);

        List<byte[]> messages = FramedMessageReader.SplitIntoMessages(anonymized);
        Assert.That(ReadField(messages[0], "PID", 5), Is.Not.EqualTo(ReadField(messages[^1], "PID", 5)));
    }

    [Test]
    public void Anonymize_QualityControl_KeepsTheTestCodeInObr2()
    {
        // R14: en un control, OBR-2 es el código de la prueba (base §7), no un dato del paciente.
        byte[] control = Encoding.Latin1.GetBytes(
            "\vMSH|^~\\&|Mindray|BS-200E|||20261105074413||ORU^R01|1|P|2.3.1||||2||ASCII|||\rOBR|1|86|ALB|Mindray^BS-200E\r\u001c\r");

        byte[] anonymized = new Anonymizer().Anonymize(control);

        Assert.That(anonymized, Is.EqualTo(control));
    }

    [Test]
    [Category("DatosLocales")]
    public void Anonymize_RealCapture_KeepsTheSizeOfEveryMessage()
    {
        byte[] original = File.ReadAllBytes(TestPaths.GetLocalDataFile(Path.Combine("capturas", "crudo_20261128_172.16.0.113.bin")));

        byte[] anonymized = new Anonymizer().Anonymize(original);

        IEnumerable<int> originalSizes = FramedMessageReader.SplitIntoMessages(original).Select(message => message.Length);
        IEnumerable<int> anonymizedSizes = FramedMessageReader.SplitIntoMessages(anonymized).Select(message => message.Length);
        Assert.That(anonymizedSizes, Is.EqualTo(originalSizes));
        Assert.That(FindChangedFields(original, anonymized).Distinct(), Is.SubsetOf(new[] { "PID-5", "OBR-2" }));
    }

    /// <summary>Compara campo por campo y devuelve los que cambiaron, como "PID-5".</summary>
    private static IEnumerable<string> FindChangedFields(byte[] original, byte[] anonymized)
    {
        List<byte[]> originalMessages = FramedMessageReader.SplitIntoMessages(original);
        List<byte[]> anonymizedMessages = FramedMessageReader.SplitIntoMessages(anonymized);

        for (int messageIndex = 0; messageIndex < originalMessages.Count; messageIndex++)
        {
            string[] originalSegments = FramedMessageReader.GetSegments(originalMessages[messageIndex]);
            string[] anonymizedSegments = FramedMessageReader.GetSegments(anonymizedMessages[messageIndex]);

            for (int segmentIndex = 0; segmentIndex < originalSegments.Length; segmentIndex++)
            {
                string[] originalFields = originalSegments[segmentIndex].Split('|');
                string[] anonymizedFields = anonymizedSegments[segmentIndex].Split('|');

                for (int position = 0; position < originalFields.Length; position++)
                {
                    if (originalFields[position] != anonymizedFields[position])
                    {
                        yield return $"{originalFields[0]}-{position}";
                    }
                }
            }
        }
    }

    private static string ReadField(byte[] message, string segmentName, int position)
    {
        string segment = FramedMessageReader.GetSegments(message).Single(text => FramedMessageReader.GetSegmentName(text) == segmentName);
        return segment.Split('|')[position];
    }
}
