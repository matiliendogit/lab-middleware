namespace LabMiddleware.Domain.Editing;

/// <summary>
/// El valor que va a la pantalla y a la hoja, antes de redondear (el redondeo es de H10 y H11), y si lleva la marca
/// única (D9).
/// </summary>
/// <param name="Number">El valor numérico; null si el resultado no es un número.</param>
/// <param name="Text">El texto tal como llegó, para un resultado que no es un número (doc 06 §6.3).</param>
public sealed record DisplayedValue(decimal? Number, string? Text, bool HasMark)
{
    /// <param name="receivedValue">El valor que mandó el equipo, si es un número.</param>
    /// <param name="receivedText">El valor que mandó el equipo, como texto.</param>
    /// <param name="current">El estado de la versión vigente, o <see cref="ResultValueState.Original"/>.</param>
    /// <param name="isChosenAmongSeveral">
    /// Si el operador lo eligió entre dos resultados o más de la misma determinación. Decisión de MATI (03/12): toda
    /// elección lleva marca, también la LDL directa elegida sobre la calculada (doc 06 §7).
    /// </param>
    public static DisplayedValue From(decimal? receivedValue, string receivedText, ResultValueState current, bool isChosenAmongSeveral)
    {
        bool hasMark = current.HasChanges || isChosenAmongSeveral;

        if (current.ManualValue is not null)
        {
            return new DisplayedValue(current.ManualValue, null, hasMark);
        }

        if (receivedValue is null)
        {
            return new DisplayedValue(null, receivedText, hasMark);
        }

        if (current.DilutionFactor is not null)
        {
            return new DisplayedValue(DilutionFactor.Apply(receivedValue.Value, current.DilutionFactor.Value), null, hasMark);
        }

        return new DisplayedValue(receivedValue, null, hasMark);
    }
}
