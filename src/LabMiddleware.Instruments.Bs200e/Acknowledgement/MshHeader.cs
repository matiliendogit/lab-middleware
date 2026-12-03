using System.Diagnostics.CodeAnalysis;
using System.Text;
using LabMiddleware.Instruments.Bs200e.Framing;

namespace LabMiddleware.Instruments.Bs200e.Acknowledgement;

/// <summary>
/// Campos del segmento MSH que hacen falta para responder el ACK y registrar el mensaje.
/// Se leen aparte del parser completo (H3): el ACK no puede esperar a ese parser ni depender
/// de que el resto del mensaje esté bien (R11, doc 04 §3).
/// </summary>
/// <param name="SendingApplication">MSH-3, por ejemplo "Mindray".</param>
/// <param name="SendingFacility">MSH-4, por ejemplo "BS-200E".</param>
/// <param name="DeviceTimestampText">MSH-7: hora del equipo, como texto y sin convertir (R28).</param>
/// <param name="MessageType">MSH-9, por ejemplo "ORU^R01".</param>
/// <param name="MessageControlId">MSH-10: número de mensaje, que el ACK devuelve.</param>
/// <param name="ResultType">MSH-16: 0 paciente, 2 control (R14).</param>
public sealed record MshHeader(
    string SendingApplication,
    string SendingFacility,
    string DeviceTimestampText,
    string MessageType,
    string MessageControlId,
    string ResultType)
{
    private const string SegmentName = "MSH";
    private const string ResultMessageType = "ORU^R01";
    private const char FieldSeparator = '|';

    /// <summary>
    /// R10: solo se responde a mensajes de resultados. Doc 04 §3: sin MSH-10 no hay con qué armar el ACK.
    /// </summary>
    public bool ShouldAcknowledge => MessageType == ResultMessageType && MessageControlId.Length > 0;

    /// <summary>
    /// Lee el MSH de un mensaje con su marco. Devuelve <c>false</c> si el mensaje no empieza con un segmento MSH.
    /// Un campo que falta queda vacío (R7).
    /// </summary>
    public static bool TryRead(byte[] framedMessage, [NotNullWhen(true)] out MshHeader? header)
    {
        header = null;

        string? firstSegment = ReadFirstSegment(framedMessage);
        if (firstSegment is null)
        {
            return false;
        }

        string[] fields = firstSegment.Split(FieldSeparator);
        if (fields[0] != SegmentName)
        {
            return false;
        }

        header = new MshHeader(
            SendingApplication: GetField(fields, 3),
            SendingFacility: GetField(fields, 4),
            DeviceTimestampText: GetField(fields, 7),
            MessageType: GetField(fields, 9),
            MessageControlId: GetField(fields, 10),
            ResultType: GetField(fields, 16));
        return true;
    }

    /// <summary>
    /// Devuelve el primer segmento, sin el &lt;VT&gt; inicial ni el &lt;CR&gt; que lo cierra, o <c>null</c> si no hay.
    /// </summary>
    private static string? ReadFirstSegment(byte[] framedMessage)
    {
        bool startsWithFrame = framedMessage.Length > 0 && framedMessage[0] == MllpBytes.VerticalTab;
        if (!startsWithFrame)
        {
            return null;
        }

        const int FirstByteAfterFrameStart = 1;
        int segmentEnd = Array.IndexOf(framedMessage, MllpBytes.CarriageReturn, FirstByteAfterFrameStart);
        if (segmentEnd < 0)
        {
            return null;
        }

        int segmentLength = segmentEnd - FirstByteAfterFrameStart;

        // R6: el equipo codifica en ISO 8859-1.
        return Encoding.Latin1.GetString(framedMessage, FirstByteAfterFrameStart, segmentLength);
    }

    /// <summary>
    /// Devuelve el campo MSH-N. Rareza de HL7: en el MSH, el propio '|' es MSH-1, así que al separar
    /// por '|' la posición 0 es "MSH", la 1 es MSH-2 y, en general, MSH-N queda en la posición N-1.
    /// </summary>
    private static string GetField(string[] fields, int fieldNumber)
    {
        int position = fieldNumber - 1;
        if (position < fields.Length)
        {
            return fields[position];
        }

        return string.Empty;
    }
}
