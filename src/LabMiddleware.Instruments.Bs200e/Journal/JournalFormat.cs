using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LabMiddleware.Instruments.Bs200e.Journal;

/// <summary>
/// Formato del diario (decisión de MATI, 02/12): JSON Lines, un registro por línea, con los bytes en base64.
/// Se lee con cualquier editor y una línea cortada por un apagón se detecta porque no es JSON válido.
/// </summary>
internal static class JournalFormat
{
    public const byte LineFeed = (byte)'\n';

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },

        // Un registro al que le falta un campo no es válido: no se completa con valores por defecto.
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <summary>El registro como una línea JSON en UTF-8, terminada en salto de línea.</summary>
    public static byte[] ToLine(JournalRecord record)
    {
        string json = JsonSerializer.Serialize(record, Options);
        return Encoding.UTF8.GetBytes(json + "\n");
    }

    /// <summary>Lee una línea (sin el salto de línea). Devuelve null si no es un registro válido.</summary>
    public static JournalRecord? FromLine(ReadOnlySpan<byte> line)
    {
        try
        {
            return JsonSerializer.Deserialize<JournalRecord>(line, Options);
        }
        catch (JsonException)
        {
            // Línea cortada o dañada: quien lee la cuenta como ilegible, no la oculta.
            return null;
        }
    }
}
