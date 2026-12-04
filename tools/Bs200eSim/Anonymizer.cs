using System.Globalization;
using System.Text;

namespace Bs200eSim;

/// <summary>
/// Reemplaza PID-5 (lo tipeado en "Pacient") y OBR-2 ("Cód bar") por un texto del mismo largo
/// (900001, 900002…, completado con "x"), para compartir un caso sin exponer pacientes (doc 11 §1.3).
/// No toca ningún otro byte: el archivo queda del mismo tamaño y con los mismos separadores.
/// </summary>
public sealed class Anonymizer
{
    private const int FirstReplacementNumber = 900001;
    private const char Padding = 'x';
    private const char FieldSeparator = '|';
    private const char SegmentEnd = '\r';
    private const int Pid5Position = 5;
    private const int Obr2Position = 2;

    // MSH-16 está en la posición 15 al separar el MSH por '|' (el propio '|' es MSH-1).
    private const int Msh16Position = 15;
    private const string QualityControlResultType = "2";

    // El mismo texto original recibe siempre el mismo reemplazo: si PID-5 y OBR-2 eran iguales, siguen iguales.
    private readonly Dictionary<string, string> _replacements = new();

    // R14: en un control de calidad, OBR-2 es el código de la prueba, no un dato del paciente (base §7).
    private bool _currentMessageIsQualityControl;

    public byte[] Anonymize(byte[] content)
    {
        // Latin-1 convierte cada byte en un carácter y vuelve exactamente igual (R6).
        string text = Encoding.Latin1.GetString(content);
        string[] segments = text.Split(SegmentEnd);

        for (int index = 0; index < segments.Length; index++)
        {
            segments[index] = AnonymizeSegment(segments[index]);
        }

        return Encoding.Latin1.GetBytes(string.Join(SegmentEnd, segments));
    }

    /// <summary>
    /// Un segmento puede empezar con bytes del marco (&lt;VT&gt;, o &lt;FS&gt; del mensaje anterior):
    /// se dejan como están y se mira el nombre que sigue.
    /// </summary>
    private string AnonymizeSegment(string segment)
    {
        int nameStart = 0;
        while (nameStart < segment.Length && char.IsControl(segment[nameStart]))
        {
            nameStart++;
        }

        string framePrefix = segment.Substring(0, nameStart);
        string[] fields = segment.Substring(nameStart).Split(FieldSeparator);

        if (fields[0] == "MSH")
        {
            _currentMessageIsQualityControl = fields.Length > Msh16Position && fields[Msh16Position] == QualityControlResultType;
        }
        else if (fields[0] == "PID")
        {
            ReplaceField(fields, Pid5Position);
        }
        else if (fields[0] == "OBR" && !_currentMessageIsQualityControl)
        {
            ReplaceField(fields, Obr2Position);
        }

        return framePrefix + string.Join(FieldSeparator, fields);
    }

    private void ReplaceField(string[] fields, int position)
    {
        if (position < fields.Length)
        {
            fields[position] = GetReplacement(fields[position]);
        }
    }

    private string GetReplacement(string original)
    {
        if (original.Length == 0)
        {
            return original;
        }

        if (!_replacements.TryGetValue(original, out string? replacement))
        {
            int number = FirstReplacementNumber + _replacements.Count;
            string digits = number.ToString(CultureInfo.InvariantCulture);
            replacement = digits.Length >= original.Length
                ? digits.Substring(0, original.Length)
                : digits.PadRight(original.Length, Padding);
            _replacements[original] = replacement;
        }

        return replacement;
    }
}
