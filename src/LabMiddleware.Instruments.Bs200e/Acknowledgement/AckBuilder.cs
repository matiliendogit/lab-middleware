using System.Globalization;
using System.Text;
using LabMiddleware.Instruments.Bs200e.Framing;

namespace LabMiddleware.Instruments.Bs200e.Acknowledgement;

/// <summary>
/// Arma el ACK del BS-200E. Es idéntico al ejemplo del manual (anexo B de la base) salvo MSH-5, MSH-6,
/// MSH-7, MSH-10, MSA-2 y MSH-16 (R9). Siempre responde AA: nunca AE ni AR (regla 2 de CLAUDE.md).
/// </summary>
public static class AckBuilder
{
    private const string HostTimeFormat = "yyyyMMddHHmmss";

    /// <param name="received">Encabezado del mensaje que se confirma. Tiene que cumplir <see cref="MshHeader.ShouldAcknowledge"/>.</param>
    /// <param name="hostTime">Hora actual del receptor, que va en MSH-7.</param>
    /// <returns>El ACK completo, con su marco, listo para una sola escritura al socket (R13).</returns>
    public static byte[] Build(MshHeader received, DateTime hostTime)
    {
        if (!received.ShouldAcknowledge)
        {
            throw new InvalidOperationException(
                $"No se responde a este mensaje: tipo '{received.MessageType}', número '{received.MessageControlId}' (R10, doc 04 §3).");
        }

        string time = hostTime.ToString(HostTimeFormat, CultureInfo.InvariantCulture);
        string messageId = received.MessageControlId;

        // R9: plantilla del manual carácter por carácter, incluidos los separadores del final.
        // MSH-3 y MSH-4 del mensaje recibido van a MSH-5 y MSH-6 del ACK.
        string mshSegment = $@"MSH|^~\&|||{received.SendingApplication}|{received.SendingFacility}|{time}||ACK^R01|{messageId}|P|2.3.1||||{received.ResultType}||ASCII|||";
        string msaSegment = $"MSA|AA|{messageId}|Message accepted|||0|";

        var ack = new List<byte>();
        ack.Add(MllpBytes.VerticalTab);
        ack.AddRange(Encoding.Latin1.GetBytes(mshSegment));
        ack.Add(MllpBytes.CarriageReturn);
        ack.AddRange(Encoding.Latin1.GetBytes(msaSegment));
        ack.Add(MllpBytes.CarriageReturn);
        ack.Add(MllpBytes.FileSeparator);
        ack.Add(MllpBytes.CarriageReturn);

        return ack.ToArray();
    }
}
