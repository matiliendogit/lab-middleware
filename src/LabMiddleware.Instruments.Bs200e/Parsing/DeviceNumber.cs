using System.Globalization;

namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Números que manda el equipo, siempre con punto decimal (base §10), por ejemplo "32.643943".
/// </summary>
public static class DeviceNumber
{
    // R24: cultura invariante, no la de Windows. Con es-AR la coma es el separador decimal y
    // "32.643943" se leería como 32643943. Solo se acepta signo y punto: nada de miles ni espacios.
    private const NumberStyles AllowedStyles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    public static bool TryParseDecimal(string text, out decimal value)
    {
        return decimal.TryParse(text, AllowedStyles, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>El número, o null si el texto no es un número.</summary>
    public static decimal? ParseOrNull(string text)
    {
        if (TryParseDecimal(text, out decimal value))
        {
            return value;
        }

        return null;
    }
}
