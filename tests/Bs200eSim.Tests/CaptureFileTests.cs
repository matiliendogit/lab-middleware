using System.Text;
using Bs200eSim;

namespace Bs200eSim.Tests;

/// <summary>
/// Separación de un archivo en mensajes, como lo hace `replay` con un crudo de ReceptorLis.
/// </summary>
[TestFixture]
public class CaptureFileTests
{
    [Test]
    public void Split_Mock_ReturnsTheSameMessagesAsTheReferenceReader()
    {
        byte[] mock = TestPaths.ReadMock("01_167541_rutina.bin");

        CaptureFile capture = CaptureFile.Split(mock);

        Assert.That(capture.Messages, Is.EqualTo(FramedMessageReader.SplitIntoMessages(mock)));
        Assert.That(capture.BytesOutsideFrames, Is.Zero);
    }

    [Test]
    public void Split_BytesOutsideFrames_AreCountedButNotSent()
    {
        byte[] mock = TestPaths.ReadMock("03_167541_dilucion.bin");
        byte[] withGarbage = [.. Encoding.Latin1.GetBytes("antes"), .. mock, .. Encoding.Latin1.GetBytes("despues")];

        CaptureFile capture = CaptureFile.Split(withGarbage);

        Assert.That(capture.Messages, Has.Count.EqualTo(1));
        Assert.That(capture.BytesOutsideFrames, Is.EqualTo("antes".Length + "despues".Length));
    }

    [TestCase("crudo_20261128_172.16.0.113.bin", 4)]
    [TestCase("crudo_20261105_172.16.0.113.bin", 1)]
    [Category("DatosLocales")]
    public void Read_RealCapture_FindsEveryMessage(string fileName, int expectedMessages)
    {
        CaptureFile capture = CaptureFile.Read(TestPaths.GetLocalDataFile(Path.Combine("capturas", fileName)));

        Assert.That(capture.Messages, Has.Count.EqualTo(expectedMessages));
        Assert.That(capture.BytesOutsideFrames, Is.Zero);
    }
}
