using System.Text;
using LabMiddleware.Instruments.Bs200e.Framing;
using LabMiddleware.Instruments.Bs200e.Tests.TestData;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// Separación de mensajes por el marco, no por las lecturas de TCP (R5; doc 08 §2.1).
/// </summary>
[TestFixture]
public class MllpFrameSplitterTests
{
    private const string RoutineMock = "01_167541_rutina.bin";

    private static readonly string[] AnnexAMessageFiles =
    [
        "anexoA_mensaje1.bin",
        "anexoA_mensaje2.bin",
        "anexoA_mensaje3.bin",
        "anexoA_mensaje4.bin",
    ];

    [Test]
    public void Append_WholeMockInOneRead_ReturnsSameMessagesAsReferenceReader()
    {
        byte[] data = TestPaths.ReadMock(RoutineMock);
        List<byte[]> expectedMessages = FramedMessageReader.SplitIntoMessages(data);

        List<MllpChunk> chunks = ReadSimulator.FeedInReadsOf(data, readSize: data.Length);

        Assert.That(chunks.Select(chunk => chunk.Kind), Is.All.EqualTo(MllpChunkKind.Message));
        Assert.That(chunks.Select(chunk => chunk.Bytes), Is.EqualTo(expectedMessages));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(7)]
    [TestCase(100)]
    public void Append_MockSplitIntoReadsOfNBytes_ReturnsSameMessagesAsReferenceReader(int readSize)
    {
        byte[] data = TestPaths.ReadMock(RoutineMock);
        List<byte[]> expectedMessages = FramedMessageReader.SplitIntoMessages(data);

        List<MllpChunk> chunks = ReadSimulator.FeedInReadsOf(data, readSize);

        Assert.That(chunks.Select(chunk => chunk.Kind), Is.All.EqualTo(MllpChunkKind.Message));
        Assert.That(chunks.Select(chunk => chunk.Bytes), Is.EqualTo(expectedMessages));
    }

    [Test]
    public void Append_BytesBeforeFrame_ReturnsOutsideFrameThenMessage()
    {
        byte[] garbage = Encoding.Latin1.GetBytes("basura");
        byte[] message = BaseDocumentMessages.ControlMessage;
        byte[] data = [.. garbage, .. message];

        List<MllpChunk> chunks = ReadSimulator.FeedInReadsOf(data, readSize: data.Length);

        Assert.That(chunks.Select(chunk => chunk.Kind), Is.EqualTo(new[] { MllpChunkKind.OutsideFrame, MllpChunkKind.Message }));
        Assert.That(chunks.Select(chunk => chunk.Bytes), Is.EqualTo(new[] { garbage, message }));
    }

    [Test]
    public void Append_OnlyBytesOutsideFrame_ReturnsThemInTheSameRead()
    {
        var splitter = new MllpFrameSplitter(ReadSimulator.DefaultMaxMessageSize);
        byte[] garbage = Encoding.Latin1.GetBytes("basura");

        IReadOnlyList<MllpChunk> chunks = splitter.Append(garbage);

        Assert.That(chunks.Single().Kind, Is.EqualTo(MllpChunkKind.OutsideFrame));
    }

    [Test]
    public void Append_StartByteInsideOpenMessage_ReturnsCutByNewStartThenMessage()
    {
        byte[] cutMessage = [FramedMessageReader.VerticalTab, .. Encoding.Latin1.GetBytes("MSH|cortado")];
        byte[] message = BaseDocumentMessages.ControlMessage;
        byte[] data = [.. cutMessage, .. message];

        List<MllpChunk> chunks = ReadSimulator.FeedInReadsOf(data, readSize: data.Length);

        Assert.That(chunks.Select(chunk => chunk.Kind), Is.EqualTo(new[] { MllpChunkKind.CutByNewStart, MllpChunkKind.Message }));
        Assert.That(chunks.Select(chunk => chunk.Bytes), Is.EqualTo(new[] { cutMessage, message }));
    }

    [Test]
    public void Append_FileSeparatorWithoutCarriageReturn_StaysInsideMessage()
    {
        // <VT> A <FS> B <CR> <FS> <CR>: el primer <FS> no va seguido de <CR>, así que no cierra.
        byte[] data =
        [
            FramedMessageReader.VerticalTab, (byte)'A',
            FramedMessageReader.FileSeparator, (byte)'B', FramedMessageReader.CarriageReturn,
            FramedMessageReader.FileSeparator, FramedMessageReader.CarriageReturn,
        ];

        List<MllpChunk> chunks = ReadSimulator.FeedInReadsOf(data, readSize: 1);

        Assert.That(chunks.Single().Kind, Is.EqualTo(MllpChunkKind.Message));
        Assert.That(chunks.Single().Bytes, Is.EqualTo(data));
    }

    [Test]
    public void Append_MessageLongerThanMaximum_ReturnsTooLarge()
    {
        byte[] message = BaseDocumentMessages.ControlMessage;
        int maxMessageSize = message.Length - 1;

        List<MllpChunk> chunks = ReadSimulator.FeedInReadsOf(message, readSize: message.Length, maxMessageSize);

        Assert.That(chunks[0].Kind, Is.EqualTo(MllpChunkKind.TooLarge));
    }

    [Test]
    public void Append_MessageLongerThanMaximum_KeepsEveryByte()
    {
        byte[] message = BaseDocumentMessages.ControlMessage;
        int maxMessageSize = 10;

        List<MllpChunk> chunks = ReadSimulator.FeedInReadsOf(message, readSize: 3, maxMessageSize);
        byte[] allReturnedBytes = chunks.SelectMany(chunk => chunk.Bytes).ToArray();

        Assert.That(allReturnedBytes, Is.EqualTo(message));
    }

    [Test]
    public void Finish_WithOpenMessage_ReturnsUnclosedAtEnd()
    {
        var splitter = new MllpFrameSplitter(ReadSimulator.DefaultMaxMessageSize);
        byte[] unclosedMessage = [FramedMessageReader.VerticalTab, .. Encoding.Latin1.GetBytes("MSH|sin cierre")];
        splitter.Append(unclosedMessage);

        IReadOnlyList<MllpChunk> chunks = splitter.Finish();

        Assert.That(chunks.Single().Kind, Is.EqualTo(MllpChunkKind.UnclosedAtEnd));
        Assert.That(chunks.Single().Bytes, Is.EqualTo(unclosedMessage));
    }

    [Test]
    public void Finish_WithNothingPending_ReturnsNothing()
    {
        var splitter = new MllpFrameSplitter(ReadSimulator.DefaultMaxMessageSize);
        splitter.Append(BaseDocumentMessages.ControlMessage);

        IReadOnlyList<MllpChunk> chunks = splitter.Finish();

        Assert.That(chunks, Is.Empty);
    }

    [Test]
    public void Constructor_WithZeroMaximum_Throws()
    {
        Assert.That(() => new MllpFrameSplitter(0), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    // Doc 08 §2.1, "mensajes pegados" (todo en una lectura) y "mensaje partido", con los bytes reales del anexo A.
    [TestCase(ReadSimulator.DefaultMaxMessageSize)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(50)]
    [Category("DatosLocales")]
    public void Append_AnnexASessionInReadsOfNBytes_ReturnsTheFourMessagesInOrder(int readSize)
    {
        byte[] session = TestPaths.ReadLocalBs200eFile("anexoA_sesion_completa.bin");
        List<byte[]> expectedMessages = AnnexAMessageFiles.Select(TestPaths.ReadLocalBs200eFile).ToList();

        List<MllpChunk> chunks = ReadSimulator.FeedInReadsOf(session, readSize);

        Assert.That(chunks.Select(chunk => chunk.Kind), Is.All.EqualTo(MllpChunkKind.Message));
        Assert.That(chunks.Select(chunk => chunk.Bytes), Is.EqualTo(expectedMessages));
    }
}
