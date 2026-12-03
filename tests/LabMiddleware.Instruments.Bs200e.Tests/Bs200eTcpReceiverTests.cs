using System.Globalization;
using System.Net.Sockets;
using System.Text;
using LabMiddleware.Instruments.Bs200e.Acknowledgement;
using LabMiddleware.Instruments.Bs200e.Framing;
using LabMiddleware.Instruments.Bs200e.Journal;
using LabMiddleware.Instruments.Bs200e.Receiving;
using LabMiddleware.Instruments.Bs200e.Tests.TestData;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// Receptor TCP real, en el mismo proceso: diario antes del ACK y reglas de conexión (R1 a R3, R8 a R13).
/// </summary>
[TestFixture]
public class Bs200eTcpReceiverTests
{
    private const string RoutineMock = "01_167541_rutina.bin";

    private static readonly TimeSpan AckTimeout = TimeSpan.FromSeconds(5);

    // Para afirmar que algo NO llegó alcanza con esperar un rato corto.
    private static readonly TimeSpan NoAckTimeout = TimeSpan.FromSeconds(1);

    [Test]
    public async Task Receiver_RoutineMock_AnswersTwelveAcksInOrder()
    {
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        using TcpClient client = await host.ConnectAsync();
        NetworkStream stream = client.GetStream();
        var acks = new AckReader(stream);

        await stream.WriteAsync(TestPaths.ReadMock(RoutineMock));

        var controlIds = new List<string?>();
        for (int i = 0; i < 12; i++)
        {
            byte[]? ack = await acks.ReadNextAsync(AckTimeout);
            controlIds.Add(ReadControlId(ack));
        }

        string[] expectedIds = Enumerable.Range(1, 12).Select(number => number.ToString(CultureInfo.InvariantCulture)).ToArray();
        Assert.That(controlIds, Is.EqualTo(expectedIds));
    }

    [Test]
    public async Task Receiver_RoutineMock_SavesExactlyItsMessagesInTheJournal()
    {
        byte[] mock = TestPaths.ReadMock(RoutineMock);
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        using TcpClient client = await host.ConnectAsync();
        await SendAndWaitForAcksAsync(client, mock, expectedAcks: 12);

        JournalReadResult journal = host.ReadJournal();

        Assert.That(journal.Entries.Select(entry => entry.Record.Kind), Is.All.EqualTo(MllpChunkKind.Message));
        Assert.That(journal.Entries.Select(entry => entry.Record.Bytes), Is.EqualTo(FramedMessageReader.SplitIntoMessages(mock)));
    }

    [Test]
    public async Task Receiver_MessageSentByteByByte_IsAnsweredOnce()
    {
        byte[] message = FirstRoutineMessage();
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        using TcpClient client = await host.ConnectAsync();
        NetworkStream stream = client.GetStream();
        var acks = new AckReader(stream);

        foreach (byte value in message)
        {
            await stream.WriteAsync(new[] { value });
        }

        Assert.That(await acks.ReadNextAsync(AckTimeout), Is.Not.Null);
        Assert.That(await acks.ReadNextAsync(NoAckTimeout), Is.Null);
    }

    [Test]
    public async Task Receiver_BytesBeforeTheFrame_AreSavedAsFragmentWithoutAck()
    {
        byte[] data = [.. Encoding.Latin1.GetBytes("basura"), .. FirstRoutineMessage()];
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        using TcpClient client = await host.ConnectAsync();
        await SendAndWaitForAcksAsync(client, data, expectedAcks: 1);

        JournalReadResult journal = host.ReadJournal();

        Assert.That(journal.Entries.Select(entry => entry.Record.Kind), Is.EqualTo(new[] { MllpChunkKind.OutsideFrame, MllpChunkKind.Message }));
    }

    [Test]
    public async Task Receiver_MessageThatIsNotOruR01_IsSavedWithoutAck()
    {
        // R10: solo se responde a ORU^R01.
        byte[] message = MessageEditor.WithField(FirstRoutineMessage(), "MSH", 9, "ADT^A01");
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        using TcpClient client = await host.ConnectAsync();
        NetworkStream stream = client.GetStream();
        var acks = new AckReader(stream);

        await stream.WriteAsync(message);

        Assert.That(await acks.ReadNextAsync(NoAckTimeout), Is.Null);
        JournalReadResult journal = await host.WaitForJournalEntriesAsync(1);
        Assert.That(journal.Entries.Single().Record.Bytes, Is.EqualTo(message));
    }

    [Test]
    public async Task Receiver_AddressNotAllowed_ClosesTheConnectionWithoutSavingAnything()
    {
        // R1: 127.0.0.1 no está en la lista, así que la conexión se cierra en el acto.
        await using ReceiverTestHost host = ReceiverTestHost.Start(allowedAddresses: ["172.16.0.113"]);
        using TcpClient client = await host.ConnectAsync();
        NetworkStream stream = client.GetStream();

        bool isClosed = await AckReader.IsClosedByReceiverAsync(stream, AckTimeout);

        Assert.That(isClosed, Is.True);
        Assert.That(host.ReadJournal().Entries, Is.Empty);
    }

    [Test]
    public async Task Receiver_ConnectionWithoutTraffic_IsNotClosed()
    {
        // R2: una conexión sin tráfico es normal. Se espera un rato y después se manda un mensaje.
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        using TcpClient client = await host.ConnectAsync();
        NetworkStream stream = client.GetStream();
        var acks = new AckReader(stream);

        await Task.Delay(TimeSpan.FromSeconds(2));
        await stream.WriteAsync(FirstRoutineMessage());

        Assert.That(await acks.ReadNextAsync(AckTimeout), Is.Not.Null);
    }

    [Test]
    public async Task Receiver_WhenTheJournalCannotBeWritten_DoesNotAnswer()
    {
        // R12: un archivo con el nombre de la carpeta del equipo hace fallar el diario.
        string journalFolder = Path.Combine(Path.GetTempPath(), "lab-middleware-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(journalFolder);
        await File.WriteAllTextAsync(Path.Combine(journalFolder, Bs200eTcpReceiver.DeviceName), "no es una carpeta");
        await using ReceiverTestHost host = ReceiverTestHost.Start(journalFolder: journalFolder);
        using TcpClient client = await host.ConnectAsync();
        NetworkStream stream = client.GetStream();
        var acks = new AckReader(stream);

        await stream.WriteAsync(FirstRoutineMessage());

        Assert.That(await acks.ReadNextAsync(NoAckTimeout), Is.Null);
    }

    [Test]
    public async Task Receiver_NewConnection_ClosesThePreviousOne()
    {
        // R3, doc 04 §1: se queda la conexión nueva.
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        using TcpClient first = await host.ConnectAsync();
        await SendAndWaitForAcksAsync(first, FirstRoutineMessage(), expectedAcks: 1);

        using TcpClient second = await host.ConnectAsync();

        Assert.That(await AckReader.IsClosedByReceiverAsync(first.GetStream(), AckTimeout), Is.True);
    }

    [Test]
    public async Task Receiver_NewConnection_KeepsAnsweringOnTheNewOne()
    {
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        using TcpClient first = await host.ConnectAsync();
        await SendAndWaitForAcksAsync(first, FirstRoutineMessage(), expectedAcks: 1);
        using TcpClient second = await host.ConnectAsync();
        var acks = new AckReader(second.GetStream());

        await second.GetStream().WriteAsync(FirstRoutineMessage());

        Assert.That(await acks.ReadNextAsync(AckTimeout), Is.Not.Null);
    }

    [Test]
    public async Task Receiver_ConnectionClosedWithAnOpenFrame_SavesItAsUnclosed()
    {
        byte[] unclosedMessage = FirstRoutineMessage()[..50];
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        using (TcpClient client = await host.ConnectAsync())
        {
            await client.GetStream().WriteAsync(unclosedMessage);
        }

        JournalReadResult journal = await host.WaitForJournalEntriesAsync(1);

        Assert.That(journal.Entries.Single().Record.Kind, Is.EqualTo(MllpChunkKind.UnclosedAtEnd));
        Assert.That(journal.Entries.Single().Record.Bytes, Is.EqualTo(unclosedMessage));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [Category("DatosLocales")]
    public async Task Receiver_AnnexAMessage_IsAnsweredWithTheAnnexBAck(int messageNumber)
    {
        byte[] message = TestPaths.ReadLocalBs200eFile($"anexoA_mensaje{messageNumber}.bin");
        byte[] expectedAck = TestPaths.ReadLocalBs200eFile($"anexoB_ack{messageNumber}.bin");
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        host.Clock.SetLocalTime(ReadAckTime(expectedAck));
        using TcpClient client = await host.ConnectAsync();
        var acks = new AckReader(client.GetStream());

        await client.GetStream().WriteAsync(message);

        Assert.That(await acks.ReadNextAsync(AckTimeout), Is.EqualTo(expectedAck));
    }

    private static byte[] FirstRoutineMessage()
    {
        return FramedMessageReader.SplitIntoMessages(TestPaths.ReadMock(RoutineMock))[0];
    }

    private static async Task SendAndWaitForAcksAsync(TcpClient client, byte[] data, int expectedAcks)
    {
        NetworkStream stream = client.GetStream();
        var acks = new AckReader(stream);
        await stream.WriteAsync(data);

        for (int i = 0; i < expectedAcks; i++)
        {
            byte[]? ack = await acks.ReadNextAsync(AckTimeout);
            Assert.That(ack, Is.Not.Null, $"Faltó el ACK {i + 1} de {expectedAcks}.");
        }
    }

    private static string? ReadControlId(byte[]? ack)
    {
        if (ack is null || !MshHeader.TryRead(ack, out MshHeader? header))
        {
            return null;
        }

        return header.MessageControlId;
    }

    private static DateTime ReadAckTime(byte[] ack)
    {
        MshHeader.TryRead(ack, out MshHeader? header);
        return DateTime.ParseExact(header!.DeviceTimestampText, "yyyyMMddHHmmss", CultureInfo.InvariantCulture);
    }
}
