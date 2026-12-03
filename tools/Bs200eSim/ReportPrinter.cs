using System.Globalization;

namespace Bs200eSim;

/// <summary>Muestra el resultado de un envío: una línea por mensaje y un resumen de latencias.</summary>
internal static class ReportPrinter
{
    public static void Print(SendReport report, SimulatorOptions options)
    {
        foreach (SentMessage message in report.Messages)
        {
            string ack = options.WaitForAcks ? (message.AckReceived ? "ACK sí" : "ACK NO") : "sin esperar ACK";
            string latency = message.LatencyMilliseconds is null ? string.Empty : FormatMilliseconds(message.LatencyMilliseconds.Value);
            Console.WriteLine($"{message.Number,4}  MSH-10={message.ControlId,-6} {message.Size,6} bytes  {ack,-15} {latency}");
        }

        Console.WriteLine($"Enviados: {report.Messages.Count}. ACK recibidos: {report.AckCount}.");

        List<double> latencies = report.Messages
            .Where(message => message.LatencyMilliseconds is not null)
            .Select(message => message.LatencyMilliseconds!.Value)
            .ToList();

        if (latencies.Count > 0)
        {
            Console.WriteLine(
                $"Latencia del ACK: mínima {FormatMilliseconds(latencies.Min())}, " +
                $"promedio {FormatMilliseconds(latencies.Average())}, máxima {FormatMilliseconds(latencies.Max())}.");
        }

        if (options.DropAfter is not null)
        {
            Console.WriteLine($"Conexión cortada a propósito después de {options.DropAfter} mensaje(s).");
        }
    }

    private static string FormatMilliseconds(double milliseconds)
    {
        return milliseconds.ToString("0.0", CultureInfo.InvariantCulture) + " ms";
    }
}
