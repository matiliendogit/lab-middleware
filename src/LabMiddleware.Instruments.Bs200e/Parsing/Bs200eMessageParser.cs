using LabMiddleware.Application.Results;
using LabMiddleware.Instruments.Bs200e.Acknowledgement;

namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Interpreta un mensaje HL7 2.3.1 del BS-200E, ya separado por el marco y guardado en el diario.
/// Corre después del ACK, nunca antes (R11). No tira excepciones por datos raros: lo que no entiende
/// lo devuelve como <see cref="UninterpretableMessage"/> o como problema del resultado, para revisión.
/// </summary>
public static class Bs200eMessageParser
{
    private const string PatientResultType = "0";
    private const string QualityControlResultType = "2";

    public static ParsedMessage Parse(byte[] framedMessage)
    {
        // Pasos 1 a 3 de doc 04 §4: Latin-1, segmentos por <CR>, campos por el separador del MSH.
        string[] segmentTexts = MessageText.ReadSegments(framedMessage);
        char? fieldSeparator = segmentTexts.Length > 0 ? Hl7Segment.ReadFieldSeparator(segmentTexts[0]) : null;
        if (fieldSeparator is null)
        {
            return new UninterpretableMessage(null, UninterpretableReason.MissingHeader);
        }

        List<Hl7Segment> segments = ParseSegments(segmentTexts, fieldSeparator.Value);
        MshHeader header = MshHeader.FromSegment(segments[0]);

        if (!header.IsResultMessage)
        {
            return new UninterpretableMessage(header, UninterpretableReason.NotAResultMessage);
        }

        // R14: MSH-16 se mira antes que cualquier otro campo, porque en un control
        // los mismos números de campo significan otra cosa (base §7).
        if (header.ResultType == PatientResultType)
        {
            return ReadPatientMessage(header, segments, fieldSeparator.Value);
        }

        if (header.ResultType == QualityControlResultType)
        {
            return ReadQualityControlMessage(header, segments);
        }

        return new UninterpretableMessage(header, UninterpretableReason.UnknownResultType);
    }

    private static List<Hl7Segment> ParseSegments(string[] segmentTexts, char fieldSeparator)
    {
        var segments = new List<Hl7Segment>();
        foreach (string text in segmentTexts)
        {
            segments.Add(Hl7Segment.Parse(text, fieldSeparator));
        }

        return segments;
    }

    private static ParsedMessage ReadPatientMessage(MshHeader header, List<Hl7Segment> segments, char fieldSeparator)
    {
        DateTime? messageTime = null;
        if (DeviceTime.TryParse(header.DeviceTimestampText, out DateTime parsedTime))
        {
            messageTime = parsedTime;
        }

        // Una hora vacía no es un problema (R7); una que vino y no se entiende, sí.
        bool messageTimeIsValid = messageTime is not null || header.DeviceTimestampText.Length == 0;

        List<PatientResult> results = PatientResultReader.ReadResults(segments, fieldSeparator, messageTimeIsValid);
        if (results.Count == 0)
        {
            return new UninterpretableMessage(header, UninterpretableReason.PatientMessageWithoutResult);
        }

        return new PatientResultMessage(header, messageTime, results);
    }

    private static ParsedMessage ReadQualityControlMessage(MshHeader header, List<Hl7Segment> segments)
    {
        QualityControlResult? control = QualityControlReader.Read(segments);
        if (control is null)
        {
            return new UninterpretableMessage(header, UninterpretableReason.QualityControlWithoutResult);
        }

        return new QualityControlMessage(header, control);
    }
}
