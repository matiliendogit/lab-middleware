using System.Globalization;
using System.Net.Sockets;
using Bs200eSim;

// Bs200eSim: actúa como el BS-200E para probar el receptor sin el equipo (doc 11, H4b).
// Nunca muestra el contenido de los mensajes, solo cantidades, tamaños y tiempos.

const int Success = 0;
const int UsageError = 1;
const int SendFailed = 2;

(SimulatorOptions? options, string? error) = SimulatorOptions.Parse(args);
if (options is null || error is not null)
{
    Console.Error.WriteLine(error);
    PrintUsage();
    return UsageError;
}

try
{
    return options.Command switch
    {
        "send" => await SendFileAsync(options.Arguments[0], options),
        "replay" => await SendFileAsync(options.Arguments[0], options),
        "scenario" => await SendFileAsync(FindScenario(options.Arguments[0]), options),
        "anonymize" => AnonymizeFile(options.Arguments[0], options.Arguments[1]),
        _ => UsageError,
    };
}
catch (FileNotFoundException exception)
{
    Console.Error.WriteLine($"No existe el archivo: {exception.FileName}");
    return UsageError;
}
catch (SocketException exception)
{
    Console.Error.WriteLine($"No se pudo conectar a {options.Host}:{options.Port}: {exception.Message}");
    return SendFailed;
}

static async Task<int> SendFileAsync(string path, SimulatorOptions options)
{
    CaptureFile capture = CaptureFile.Read(path);
    Console.WriteLine($"{capture.Messages.Count} mensaje(s) en el archivo; {capture.BytesOutsideFrames} bytes fuera de marco (no se mandan).");

    var sender = new MessageSender(options);
    SendReport report = await sender.SendAsync(capture.Messages, CancellationToken.None);

    ReportPrinter.Print(report, options);

    bool allAcked = !options.WaitForAcks || report.AckCount == report.Messages.Count;
    return allAcked ? Success : SendFailed;
}

static string FindScenario(string name)
{
    string fileName = name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) ? name : name + ".bin";
    return Path.Combine(AppContext.BaseDirectory, "scenarios", fileName);
}

static int AnonymizeFile(string inputPath, string outputPath)
{
    byte[] original = File.ReadAllBytes(inputPath);
    byte[] anonymized = new Anonymizer().Anonymize(original);
    File.WriteAllBytes(outputPath, anonymized);

    int messageCount = CaptureFile.Split(anonymized).Messages.Count;
    Console.WriteLine(string.Create(
        CultureInfo.InvariantCulture,
        $"{messageCount} mensaje(s) anonimizados en {outputPath}. Mismo tamaño: {(original.Length == anonymized.Length ? "sí" : "NO")}."));
    return Success;
}

static void PrintUsage()
{
    Console.Error.WriteLine("""
        Uso: Bs200eSim <comando> <argumentos> [opciones]

        Comandos:
          send <archivo.bin>               Manda los mensajes del archivo y espera cada ACK (hasta 5 s).
          replay <crudo.bin>               Igual, para un registro crudo de ReceptorLis: informa los bytes fuera de marco.
          scenario <nombre>                Manda un mock de la carpeta scenarios (por ejemplo, 01_167541_rutina).
          anonymize <entrada> <salida>     Reemplaza PID-5 y OBR-2 por un texto del mismo largo.

        Opciones:
          --host <ip>          Receptor (por defecto 127.0.0.1).
          --port <n>           Puerto (por defecto 5150).
          --split <n>          Manda cada mensaje en escrituras de n bytes.
          --concat             Manda todos los mensajes en una sola escritura.
          --delay <ms>         Pausa entre mensajes.
          --no-ack-wait        No espera los ACK.
          --drop-after <n>     Manda n mensajes y corta la conexión.
        """);
}
