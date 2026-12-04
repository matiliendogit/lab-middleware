using System.Globalization;
using LabMiddleware.Instruments.Bs200e.Acknowledgement;
using LabMiddleware.Instruments.Bs200e.Framing;
using LabMiddleware.Instruments.Bs200e.Tests.TestData;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// El ACK es byte a byte el del manual, salvo los campos variables (R9, R13; doc 08 §2.1).
/// </summary>
[TestFixture]
public class AckBuilderTests
{
    private const string DeviceTimeFormat = "yyyyMMddHHmmss";

    [Test]
    public void Build_ForFirstMockMessage_IsByteIdenticalToAckInBase()
    {
        // El primer mensaje del mock tiene MSH-10 = 1 y MSH-16 = 0, igual que el mensaje 1 del 28/11.
        byte[] message = FramedMessageReader.SplitIntoMessages(TestPaths.ReadMock("01_167541_rutina.bin"))[0];
        MshHeader.TryRead(message, out MshHeader? header);
        var ackTimeInBase = new DateTime(2026, 11, 28, 20, 47, 26);

        byte[] ack = AckBuilder.Build(header!, ackTimeInBase);

        Assert.That(ack, Is.EqualTo(BaseDocumentMessages.AckForMessage1));
    }

    [Test]
    public void Build_ForControlMessage_EchoesResultTypeTwo()
    {
        MshHeader.TryRead(BaseDocumentMessages.ControlMessage, out MshHeader? header);

        byte[] ack = AckBuilder.Build(header!, DateTime.Now);

        MshHeader.TryRead(ack, out MshHeader? ackHeader);
        Assert.That(ackHeader!.ResultType, Is.EqualTo("2"));
    }

    [Test]
    [SetCulture("es-AR")]
    public void Build_PutsHostTimeInMsh7()
    {
        MshHeader.TryRead(BaseDocumentMessages.ControlMessage, out MshHeader? header);
        var hostTime = new DateTime(2026, 12, 2, 15, 30, 45);

        byte[] ack = AckBuilder.Build(header!, hostTime);

        MshHeader.TryRead(ack, out MshHeader? ackHeader);
        Assert.That(ackHeader!.DeviceTimestampText, Is.EqualTo("20261202153045"));
    }

    [Test]
    public void Build_ReturnsOneCompleteFrame()
    {
        MshHeader.TryRead(BaseDocumentMessages.ControlMessage, out MshHeader? header);

        byte[] ack = AckBuilder.Build(header!, DateTime.Now);

        List<byte[]> framedMessages = FramedMessageReader.SplitIntoMessages(ack);
        Assert.That(framedMessages.Single(), Is.EqualTo(ack));
    }

    [Test]
    public void Build_ForMessageThatShouldNotBeAcknowledged_Throws()
    {
        var header = new MshHeader("Mindray", "BS-200E", "20261128204726", "ADT^A01", "1", "0");

        Assert.That(() => AckBuilder.Build(header, DateTime.Now), Throws.InvalidOperationException);
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [Category("DatosLocales")]
    public void Build_ForAnnexAMessage_IsByteIdenticalToAnnexBAck(int messageNumber)
    {
        byte[] message = TestPaths.ReadLocalBs200eFile($"anexoA_mensaje{messageNumber}.bin");
        byte[] expectedAck = TestPaths.ReadLocalBs200eFile($"anexoB_ack{messageNumber}.bin");
        MshHeader.TryRead(message, out MshHeader? header);

        byte[] ack = AckBuilder.Build(header!, ReadAckTime(expectedAck));

        Assert.That(ack, Is.EqualTo(expectedAck));
    }

    [Test]
    [Category("DatosLocales")]
    public void Build_ForAnnexASessionInSmallReads_ReturnsFourAcksInOrder()
    {
        byte[] session = TestPaths.ReadLocalBs200eFile("anexoA_sesion_completa.bin");
        List<byte[]> expectedAcks = new[] { 1, 2, 3, 4 }
            .Select(number => TestPaths.ReadLocalBs200eFile($"anexoB_ack{number}.bin"))
            .ToList();

        List<MllpChunk> chunks = ReadSimulator.FeedInReadsOf(session, readSize: 3);
        var acks = new List<byte[]>();
        for (int index = 0; index < chunks.Count; index++)
        {
            MshHeader.TryRead(chunks[index].Bytes, out MshHeader? header);
            acks.Add(AckBuilder.Build(header!, ReadAckTime(expectedAcks[index])));
        }

        Assert.That(acks, Is.EqualTo(expectedAcks));
    }

    /// <summary>Hora que se usó en un ACK real (su MSH-7), para comparar byte por byte.</summary>
    private static DateTime ReadAckTime(byte[] ack)
    {
        MshHeader.TryRead(ack, out MshHeader? ackHeader);
        return DateTime.ParseExact(ackHeader!.DeviceTimestampText, DeviceTimeFormat, CultureInfo.InvariantCulture);
    }
}
