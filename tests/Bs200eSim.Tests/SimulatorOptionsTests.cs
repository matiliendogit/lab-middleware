using Bs200eSim;

namespace Bs200eSim.Tests;

/// <summary>
/// Lectura de la línea de comandos de Bs200eSim (doc 11, H4b).
/// </summary>
[TestFixture]
public class SimulatorOptionsTests
{
    [Test]
    public void Parse_SendWithoutOptions_UsesTheDefaults()
    {
        (SimulatorOptions? options, string? error) = SimulatorOptions.Parse(["send", "archivo.bin"]);

        Assert.That(error, Is.Null);
        Assert.That(options!.Command, Is.EqualTo("send"));
        Assert.That(options.Arguments, Is.EqualTo(new[] { "archivo.bin" }));
        Assert.That(options.Host, Is.EqualTo("127.0.0.1"));
        Assert.That(options.Port, Is.EqualTo(5150));
        Assert.That(options.WaitForAcks, Is.True);
        Assert.That(options.SplitSize, Is.Null);
        Assert.That(options.Concatenate, Is.False);
        Assert.That(options.DropAfter, Is.Null);
    }

    [Test]
    public void Parse_AllOptions_ReadsEachOne()
    {
        string[] args = ["send", "archivo.bin", "--host", "172.16.0.187", "--port", "5151", "--split", "3", "--delay", "100", "--no-ack-wait", "--drop-after", "2"];

        (SimulatorOptions? options, _) = SimulatorOptions.Parse(args);

        Assert.That(options!.Host, Is.EqualTo("172.16.0.187"));
        Assert.That(options.Port, Is.EqualTo(5151));
        Assert.That(options.SplitSize, Is.EqualTo(3));
        Assert.That(options.DelayMilliseconds, Is.EqualTo(100));
        Assert.That(options.WaitForAcks, Is.False);
        Assert.That(options.DropAfter, Is.EqualTo(2));
    }

    [Test]
    public void Parse_Anonymize_TakesInputAndOutput()
    {
        (SimulatorOptions? options, _) = SimulatorOptions.Parse(["anonymize", "entrada.bin", "salida.bin"]);

        Assert.That(options!.Arguments, Is.EqualTo(new[] { "entrada.bin", "salida.bin" }));
    }

    [TestCase(new string[0], "Falta el comando")]
    [TestCase(new[] { "borrar", "x.bin" }, "Comando desconocido")]
    [TestCase(new[] { "send" }, "necesita 1 argumento")]
    [TestCase(new[] { "anonymize", "entrada.bin" }, "necesita 2 argumento")]
    [TestCase(new[] { "send", "x.bin", "--verbose" }, "Opción desconocida")]
    [TestCase(new[] { "send", "x.bin", "--port", "abc" }, "--port tiene que ser")]
    [TestCase(new[] { "send", "x.bin", "--port" }, "Falta el valor de --port")]
    [TestCase(new[] { "send", "x.bin", "--split", "0" }, "--split tiene que ser")]
    [TestCase(new[] { "send", "x.bin", "--split", "3", "--concat" }, "no se pueden usar juntos")]
    public void Parse_InvalidArguments_ExplainsTheError(string[] args, string expectedError)
    {
        (SimulatorOptions? options, string? error) = SimulatorOptions.Parse(args);

        Assert.That(options, Is.Null);
        Assert.That(error, Does.Contain(expectedError));
    }
}
