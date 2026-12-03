using System.Globalization;

namespace LabMiddleware.Domain.Editing;

/// <summary>
/// Lee un número tipeado por el operador (una corrección). Decisión de MATI (03/12): vale la coma o el punto como
/// separador decimal, pero uno solo, porque no se usa separador de miles (D21): "1.250,5" se rechaza.
/// </summary>
public static class OperatorNumberParser
{
    private const char Comma = ',';
    private const char Dot = '.';

    public static bool TryParse(string text, out decimal value)
    {
        value = 0m;
        string trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        int separators = trimmed.Count(character => character == Comma || character == Dot);
        if (separators > 1)
        {
            return false;
        }

        // R24: con el separador ya normalizado a punto, se parsea siempre con la cultura invariante.
        string withDot = trimmed.Replace(Comma, Dot);
        return decimal.TryParse(withDot, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }
}
