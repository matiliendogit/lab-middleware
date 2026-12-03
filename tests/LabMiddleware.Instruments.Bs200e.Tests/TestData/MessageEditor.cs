namespace LabMiddleware.Instruments.Bs200e.Tests.TestData;

/// <summary>
/// Arma variantes de un mensaje (por ejemplo, de un mock) para probar casos raros que el equipo
/// no mandó: cambiar un campo, sacar, repetir o recortar un segmento. Devuelve el mensaje con su marco.
/// </summary>
internal static class MessageEditor
{
    public static byte[] WithField(byte[] framedMessage, string segmentName, int fieldNumber, string value)
    {
        string[] segments = FramedMessageReader.GetSegments(framedMessage);
        int index = FindSegment(segments, segmentName);

        string[] fields = segments[index].Split(FramedMessageReader.FieldSeparator);
        fields[FieldPosition(segmentName, fieldNumber)] = value;
        segments[index] = string.Join(FramedMessageReader.FieldSeparator, fields);

        return BaseDocumentMessages.Frame(segments);
    }

    public static byte[] WithoutSegment(byte[] framedMessage, string segmentName)
    {
        string[] segments = FramedMessageReader.GetSegments(framedMessage);
        string[] remaining = segments.Where(segment => FramedMessageReader.GetSegmentName(segment) != segmentName).ToArray();

        return BaseDocumentMessages.Frame(remaining);
    }

    /// <summary>Agrega al final otro segmento igual al primero con ese nombre (por ejemplo, un segundo OBX).</summary>
    public static byte[] WithSegmentRepeated(byte[] framedMessage, string segmentName)
    {
        string[] segments = FramedMessageReader.GetSegments(framedMessage);
        string repeated = segments[FindSegment(segments, segmentName)];

        return BaseDocumentMessages.Frame([.. segments, repeated]);
    }

    /// <summary>Recorta un segmento para que termine en el campo <paramref name="lastFieldNumber"/>.</summary>
    public static byte[] WithSegmentCutAfterField(byte[] framedMessage, string segmentName, int lastFieldNumber)
    {
        string[] segments = FramedMessageReader.GetSegments(framedMessage);
        int index = FindSegment(segments, segmentName);

        string[] fields = segments[index].Split(FramedMessageReader.FieldSeparator);
        int fieldsToKeep = FieldPosition(segmentName, lastFieldNumber) + 1;
        segments[index] = string.Join(FramedMessageReader.FieldSeparator, fields.Take(fieldsToKeep));

        return BaseDocumentMessages.Frame(segments);
    }

    private static int FindSegment(string[] segments, string segmentName)
    {
        int index = Array.FindIndex(segments, segment => FramedMessageReader.GetSegmentName(segment) == segmentName);
        if (index < 0)
        {
            throw new ArgumentException($"El mensaje no tiene segmento {segmentName}.", nameof(segmentName));
        }

        return index;
    }

    // En el MSH el propio '|' es MSH-1: MSH-N está en la posición N-1. En los demás, en la N.
    private static int FieldPosition(string segmentName, int fieldNumber)
    {
        return segmentName == "MSH" ? fieldNumber - 1 : fieldNumber;
    }
}
