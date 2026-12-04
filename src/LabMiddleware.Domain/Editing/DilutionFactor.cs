namespace LabMiddleware.Domain.Editing;

/// <summary>
/// El factor de una dilución manual (D8; doc 06 §6.1): el campo es "multiplicar por" y acepta solo el multiplicador
/// final (5, no "1:5"), así no hay interpretación posible.
/// </summary>
public static class DilutionFactor
{
    /// <summary>[Propuesta] Diluir siempre multiplica por más de 1: un factor de 1 o menos es un error de carga.</summary>
    public const decimal MinimumExclusive = 1m;

    public static bool IsValid(decimal factor)
    {
        return factor > MinimumExclusive;
    }

    /// <summary>
    /// El valor recibido por el factor, en decimal exacto y sin redondear (R24): el redondeo con los decimales del
    /// mapeo es de la presentación (R25, H10).
    /// </summary>
    public static decimal Apply(decimal receivedValue, decimal factor)
    {
        return receivedValue * factor;
    }
}
