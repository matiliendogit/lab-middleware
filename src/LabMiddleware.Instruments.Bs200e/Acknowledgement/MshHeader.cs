using System.Diagnostics.CodeAnalysis;
using LabMiddleware.Instruments.Bs200e.Parsing;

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
    private const string ResultMessageType = "ORU^R01";

    /// <summary>R10: MSH-9 = ORU^R01, mensaje de resultados.</summary>
    public bool IsResultMessage => MessageType == ResultMessageType;

    /// <summary>
    /// R10: solo se responde a mensajes de resultados. Doc 04 §3: sin MSH-10 no hay con qué armar el ACK.
    /// </summary>
    public bool ShouldAcknowledge => IsResultMessage && MessageControlId.Length > 0;

    /// <summary>
    /// Lee el MSH de un mensaje con su marco. Devuelve <c>false</c> si el mensaje no empieza con un segmento MSH.
    /// Un campo que falta queda vacío (R7).
    /// </summary>
    public static bool TryRead(byte[] framedMessage, [NotNullWhen(true)] out MshHeader? header)
    {
        header = null;

        string[] segmentTexts = MessageText.ReadSegments(framedMessage);
        if (segmentTexts.Length == 0)
        {
            return false;
        }

        string firstSegmentText = segmentTexts[0];
        char? fieldSeparator = Hl7Segment.ReadFieldSeparator(firstSegmentText);
        if (fieldSeparator is null)
        {
            return false;
        }

        header = FromSegment(Hl7Segment.Parse(firstSegmentText, fieldSeparator.Value));
        return true;
    }

    /// <summary>Arma el encabezado a partir de un segmento MSH ya separado en campos.</summary>
    public static MshHeader FromSegment(Hl7Segment msh)
    {
        return new MshHeader(
            SendingApplication: msh.GetField(3),
            SendingFacility: msh.GetField(4),
            DeviceTimestampText: msh.GetField(7),
            MessageType: msh.GetField(9),
            MessageControlId: msh.GetField(10),
            ResultType: msh.GetField(16));
    }
}
