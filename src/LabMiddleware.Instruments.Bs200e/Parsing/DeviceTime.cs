using System.Globalization;

namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Horas del reloj del equipo (MSH-7, OBR-7), con formato AAAAMMDDhhmmss y sin milisegundos (base §6).
/// Son hora local del equipo, sin zona (doc 04 §4.3).
/// </summary>
public static class DeviceTime
{
    private const string Format = "yyyyMMddHHmmss";

    public static bool TryParse(string text, out DateTime time)
    {
        return DateTime.TryParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
    }
}
