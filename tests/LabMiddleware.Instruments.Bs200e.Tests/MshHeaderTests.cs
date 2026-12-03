using LabMiddleware.Instruments.Bs200e.Acknowledgement;
using LabMiddleware.Instruments.Bs200e.Tests.TestData;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// Lectura de los campos del MSH que necesita el ACK (doc 04 §3).
/// </summary>
[TestFixture]
public class MshHeaderTests
{
    [Test]
    public void TryRead_ControlMessageFromBase_ReadsHeaderFields()
    {
        byte[] message = BaseDocumentMessages.ControlMessage;
        var expectedHeader = new MshHeader(
            SendingApplication: "Mindray",
            SendingFacility: "BS-200E",
            DeviceTimestampText: "20261105074413",
            MessageType: "ORU^R01",
            MessageControlId: "1",
            ResultType: "2");

        bool wasRead = MshHeader.TryRead(message, out MshHeader? header);

        Assert.That(wasRead, Is.True);
        Assert.That(header, Is.EqualTo(expectedHeader));
    }

    [Test]
    public void TryRead_MessageNotStartingWithMsh_ReturnsFalse()
    {
        byte[] message = BaseDocumentMessages.Frame("PID|1||||900001");

        bool wasRead = MshHeader.TryRead(message, out _);

        Assert.That(wasRead, Is.False);
    }

    [Test]
    public void TryRead_BytesWithoutFrameStart_ReturnsFalse()
    {
        byte[] messageWithoutFrameStart = BaseDocumentMessages.ControlMessage[1..];

        bool wasRead = MshHeader.TryRead(messageWithoutFrameStart, out _);

        Assert.That(wasRead, Is.False);
    }

    [Test]
    public void TryRead_ShortMsh_LeavesMissingFieldsEmpty()
    {
        // R7: si falta un campo, se toma como vacío.
        byte[] message = BaseDocumentMessages.Frame(@"MSH|^~\&|Mindray|BS-200E");

        MshHeader.TryRead(message, out MshHeader? header);

        Assert.That(header!.SendingFacility, Is.EqualTo("BS-200E"));
        Assert.That(header.MessageType, Is.Empty);
        Assert.That(header.ResultType, Is.Empty);
    }

    [TestCase("ORU^R01", "1", true)]
    [TestCase("ADT^A01", "1", false)]
    [TestCase("", "1", false)]
    [TestCase("ORU^R01", "", false)]
    public void ShouldAcknowledge_OnlyForResultMessagesWithControlId(string messageType, string controlId, bool expected)
    {
        var header = new MshHeader("Mindray", "BS-200E", "20261128204726", messageType, controlId, "0");

        Assert.That(header.ShouldAcknowledge, Is.EqualTo(expected));
    }
}
