using System.Text;
using LabMiddleware.Instruments.Bs200e.Framing;

namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Pasa un mensaje con su marco a texto, separado en segmentos.
/// </summary>
internal static class MessageText
{
    private const int FrameStartLength = 1;
    private const int FrameEndLength = 2;

    /// <summary>
    /// Devuelve los segmentos de un mensaje con su marco, sin el marco ni los segmentos vacíos.
    /// Si los bytes no empiezan con &lt;VT&gt;, no hay segmentos.
    /// </summary>
    public static string[] ReadSegments(byte[] framedMessage)
    {
        bool startsWithFrame = framedMessage.Length > 0 && framedMessage[0] == MllpBytes.VerticalTab;
        if (!startsWithFrame)
        {
            return [];
        }

        int contentLength = framedMessage.Length - FrameStartLength;
        if (EndsWithFrameEnd(framedMessage))
        {
            contentLength -= FrameEndLength;
        }

        // R6: el equipo codifica en ISO 8859-1.
        string text = Encoding.Latin1.GetString(framedMessage, FrameStartLength, contentLength);

        // Cada segmento termina en <CR>, incluido el último: el vacío del final se ignora (doc 04 §4, paso 2).
        return text.Split((char)MllpBytes.CarriageReturn, StringSplitOptions.RemoveEmptyEntries);
    }

    private static bool EndsWithFrameEnd(byte[] framedMessage)
    {
        int length = framedMessage.Length;
        return length >= FrameStartLength + FrameEndLength
            && framedMessage[length - 2] == MllpBytes.FileSeparator
            && framedMessage[length - 1] == MllpBytes.CarriageReturn;
    }
}
