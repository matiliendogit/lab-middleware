using System.Globalization;

namespace LabMiddleware.Domain.Editing;

/// <summary>
/// El texto de un valor para la pantalla y la hoja (D21, R25). El front nunca convierte ni redondea (regla 4, K28):
/// recibe este texto.
/// </summary>
public static class ValueFormatter
{
    private const char DecimalComma = ',';

    // Sin separador de miles (D21) y sin ceros de más; el "#" alcanza para la escala máxima de decimal (28).
    private const string WithoutTrailingZeros = "0.############################";

    /// <param name="decimals">
    /// Los decimales del mapeo. Null si el laboratorio todavía no los cargó (P-D4): el valor va como lo mandó el
    /// equipo, sin ceros de más (decisión de MATI, 03/12).
    /// </param>
    public static string Format(DisplayedValue value, int? decimals)
    {
        if (value.Number is null)
        {
            return value.Text ?? "";
        }

        return Format(value.Number.Value, decimals);
    }

    public static string Format(decimal number, int? decimals)
    {
        string invariantText;
        if (decimals is null)
        {
            invariantText = number.ToString(WithoutTrailingZeros, CultureInfo.InvariantCulture);
        }
        else
        {
            // P10 [Pendiente]: redondeo medio hacia arriba, provisorio hasta que el laboratorio confirme el del LIS.
            decimal rounded = Math.Round(number, decimals.Value, MidpointRounding.AwayFromZero);
            invariantText = rounded.ToString("F" + decimals.Value.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        return invariantText.Replace('.', DecimalComma);
    }
}
