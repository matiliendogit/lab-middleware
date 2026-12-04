namespace LabMiddleware.Domain.Editing;

/// <summary>
/// Por qué se creó una versión del valor de un resultado (doc 03 <c>motivo_edicion</c>; D7). Cada motivo tiene su
/// comportamiento en el código, así que es una lista fija. Todos los que cambian o marcan el valor llevan la misma
/// marca en la hoja (D9).
/// </summary>
public enum EditReason
{
    /// <summary>Se aplicó un factor de dilución: el valor se calcula (D8).</summary>
    ManualDilution,

    /// <summary>El operador tipeó el valor correcto.</summary>
    Correction,

    /// <summary>Se marcó como dudoso, sin cambiar el valor.</summary>
    Doubtful,

    /// <summary>Se quitó la marca de dudoso.</summary>
    DoubtfulRemoved,

    /// <summary>Se volvió al valor que mandó el equipo: sin factor, sin corrección y sin marca (D6).</summary>
    RestoredOriginal,
}
