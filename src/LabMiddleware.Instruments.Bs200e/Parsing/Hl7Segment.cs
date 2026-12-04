namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Un segmento HL7 (MSH, PID, OBR, OBX…) con sus campos separados. Los campos se leen por número (R7).
/// </summary>
public sealed class Hl7Segment
{
    private const string HeaderSegmentName = "MSH";
    private const int FieldSeparatorPositionInHeader = 3;

    private readonly string[] _fields;
    private readonly char _fieldSeparator;

    private Hl7Segment(string[] fields, char fieldSeparator)
    {
        _fields = fields;
        _fieldSeparator = fieldSeparator;
    }

    /// <summary>Nombre del segmento: "MSH", "PID", "OBR", "OBX".</summary>
    public string Name => _fields[0];

    public static Hl7Segment Parse(string text, char fieldSeparator)
    {
        return new Hl7Segment(text.Split(fieldSeparator), fieldSeparator);
    }

    /// <summary>Un segmento que no vino en el mensaje: todos sus campos son vacíos (R7).</summary>
    public static Hl7Segment Missing(char fieldSeparator)
    {
        return new Hl7Segment([string.Empty], fieldSeparator);
    }

    /// <summary>
    /// El separador de campos es el carácter que sigue a "MSH" (doc 04 §4, paso 3; hoy '|').
    /// Devuelve null si el texto no es un segmento MSH.
    /// </summary>
    public static char? ReadFieldSeparator(string headerSegmentText)
    {
        bool isHeader = headerSegmentText.StartsWith(HeaderSegmentName, StringComparison.Ordinal);
        bool hasSeparator = headerSegmentText.Length > FieldSeparatorPositionInHeader;
        if (!isHeader || !hasSeparator)
        {
            return null;
        }

        return headerSegmentText[FieldSeparatorPositionInHeader];
    }

    /// <summary>Devuelve el campo número <paramref name="fieldNumber"/>, o vacío si el segmento no lo trae (R7).</summary>
    public string GetField(int fieldNumber)
    {
        if (fieldNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(fieldNumber), fieldNumber, "Los campos HL7 se numeran desde 1.");
        }

        bool isHeader = Name == HeaderSegmentName;
        if (isHeader && fieldNumber == 1)
        {
            return _fieldSeparator.ToString();
        }

        // Rareza de HL7 (doc 04 §4): en el MSH, el propio separador es MSH-1, así que al separar por él
        // la posición 1 es MSH-2 y, en general, MSH-N queda en la posición N-1.
        // En los demás segmentos, el campo N está en la posición N (la 0 es el nombre).
        int position = isHeader ? fieldNumber - 1 : fieldNumber;
        if (position < _fields.Length)
        {
            return _fields[position];
        }

        return string.Empty;
    }
}
