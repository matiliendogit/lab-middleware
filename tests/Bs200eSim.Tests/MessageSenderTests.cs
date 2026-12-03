using System.Globalization;
using Bs200eSim;

namespace Bs200eSim.Tests;

/// <summary>
/// Bs200eSim contra un receptor real en el mismo proceso: lo que manda llega y se confirma.
/// </summary>
[TestFixture]
public class MessageSenderTests
{
    private const string RoutineMock = "01_167541_rutina.bin";
    private const int RoutineMockMessageCount = 12;

    // Las opciones van en un texto separado por espacios: un arreglo solo no se puede pasar a [TestCase].
    [TestCase("")]
    [TestCase("--split 3")]
    [TestCase("--concat")]
    public async Task Send_RoutineMock_GetsTwelveAcks(string extraOptions)
    {
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        MessageSender sender = CreateSender(host, extraOptions.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        CaptureFile capture = CaptureFile.Split(TestPaths.ReadMock(RoutineMock));

        SendReport report = await sender.SendAsync(capture.Messages, CancellationToken.None);

        Assert.That(report.Messages, Has.Count.EqualTo(RoutineMockMessageCount));
        Assert.That(report.AckCount, Is.EqualTo(RoutineMockMessageCount));
    }

    [Test]
    public async Task Send_RoutineMock_ReportsTheControlIdOfEachMessage()
    {
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        MessageSender sender = CreateSender(host, []);
        CaptureFile capture = CaptureFile.Split(TestPaths.ReadMock(RoutineMock));

        SendReport report = await sender.SendAsync(capture.Messages, CancellationToken.None);

        string[] expectedIds = Enumerable.Range(1, RoutineMockMessageCount).Select(number => number.ToString(CultureInfo.InvariantCulture)).ToArray();
        Assert.That(report.Messages.Select(message => message.ControlId), Is.EqualTo(expectedIds));
    }

    [Test]
    public async Task Send_WithDropAfter_SendsOnlyThoseMessages()
    {
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        MessageSender sender = CreateSender(host, ["--drop-after", "2"]);
        CaptureFile capture = CaptureFile.Split(TestPaths.ReadMock(RoutineMock));

        SendReport report = await sender.SendAsync(capture.Messages, CancellationToken.None);

        Assert.That(report.Messages, Has.Count.EqualTo(2));
        Assert.That((await host.WaitForJournalEntriesAsync(2)).Entries, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task Send_WithoutWaitingForAcks_StillDeliversEveryMessage()
    {
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        MessageSender sender = CreateSender(host, ["--no-ack-wait"]);
        CaptureFile capture = CaptureFile.Split(TestPaths.ReadMock(RoutineMock));

        SendReport report = await sender.SendAsync(capture.Messages, CancellationToken.None);

        Assert.That(report.AckCount, Is.Zero);
        Assert.That((await host.WaitForJournalEntriesAsync(RoutineMockMessageCount)).Entries, Has.Count.EqualTo(RoutineMockMessageCount));
    }

    [Test]
    [Category("DatosLocales")]
    public async Task Replay_AnnexASession_SendsFourMessagesAndGetsFourAcks()
    {
        await using ReceiverTestHost host = ReceiverTestHost.Start();
        MessageSender sender = CreateSender(host, []);
        CaptureFile capture = CaptureFile.Read(TestPaths.GetLocalDataFile(Path.Combine("bs200e", "anexoA_sesion_completa.bin")));

        SendReport report = await sender.SendAsync(capture.Messages, CancellationToken.None);

        Assert.That(report.Messages, Has.Count.EqualTo(4));
        Assert.That(report.AckCount, Is.EqualTo(4));
    }

    private static MessageSender CreateSender(ReceiverTestHost host, string[] extraOptions)
    {
        string[] args = ["send", "no-se-usa.bin", "--port", host.Port.ToString(CultureInfo.InvariantCulture), .. extraOptions];
        (SimulatorOptions? options, string? error) = SimulatorOptions.Parse(args);
        Assert.That(error, Is.Null);

        return new MessageSender(options!);
    }
}
