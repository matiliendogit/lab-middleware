using System.Text;

namespace LabMiddleware.Instruments.Bs200e.Tests.TestData;

/// <summary>
/// Lee archivos de prueba del BS-200E: los separa en mensajes por el marco y los mensajes en segmentos.
/// Solo sirve para verificar los datos de prueba; el separador de producción llega en H2.
/// </summary>
internal static class FramedMessageReader
{
    /// <summary>Inicio de mensaje (&lt;VT&gt;).</summary>
    public const byte VerticalTab = 0x0B;

    /// <summary>Fin de mensaje (&lt;FS&gt;), siempre seguido de <see cref="CarriageReturn"/>.</summary>
    public const byte FileSeparator = 0x1C;

    /// <summary>Fin de segmento (&lt;CR&gt;).</summary>
    public const byte CarriageReturn = 0x0D;

    /// <summary>El equipo nunca lo manda (base §4).</summary>
    public const byte LineFeed = 0x0A;

    public const char FieldSeparator = '|';

    private const int NoOpenMessage = -1;

    /// <summary>
    /// Devuelve los mensajes completos, cada uno con su marco (de &lt;VT&gt; a &lt;FS&gt;&lt;CR&gt;).
    /// Los bytes fuera de marco y un mensaje sin cerrar quedan afuera: por eso, si la suma de los
    /// tamaños no da el tamaño del archivo, el archivo tiene basura.
    /// </summary>
    public static List<byte[]> SplitIntoMessages(byte[] data)
    {
        var messages = new List<byte[]>();
        int messageStart = NoOpenMessage;

        for (int i = 0; i < data.Length; i++)
        {
            bool isMessageStart = data[i] == VerticalTab;
            bool isMessageEnd = data[i] == FileSeparator
                && i + 1 < data.Length
                && data[i + 1] == CarriageReturn;

            if (isMessageStart && messageStart == NoOpenMessage)
            {
                messageStart = i;
            }
            else if (isMessageEnd && messageStart != NoOpenMessage)
            {
                int lastByteOfMessage = i + 1;
                byte[] message = data[messageStart..(lastByteOfMessage + 1)];
                messages.Add(message);

                messageStart = NoOpenMessage;
                i = lastByteOfMessage;
            }
        }

        return messages;
    }

    /// <summary>
    /// Devuelve los segmentos de un mensaje enmarcado (MSH, PID, OBR, OBX...), sin el marco ni el &lt;CR&gt; final.
    /// Usa ISO 8859-1, la codificación del equipo.
    /// </summary>
    public static string[] GetSegments(byte[] framedMessage)
    {
        // Se saca el <VT> del principio y el <FS><CR> del final.
        byte[] content = framedMessage[1..^2];
        string text = Encoding.Latin1.GetString(content);

        return text.Split((char)CarriageReturn, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Nombre del segmento: lo que está antes del primer separador (por ejemplo, "PID").</summary>
    public static string GetSegmentName(string segment)
    {
        return segment.Split(FieldSeparator)[0];
    }

    public static int CountFieldSeparators(string segment)
    {
        return segment.Count(character => character == FieldSeparator);
    }
}
