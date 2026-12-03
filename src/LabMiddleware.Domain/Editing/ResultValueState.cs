namespace LabMiddleware.Domain.Editing;

/// <summary>
/// Cómo está el valor de un resultado en una versión: con factor, con corrección y si es dudoso. Cada versión guarda
/// el estado completo, así la vigente se lee sola, sin recorrer las anteriores.
/// </summary>
/// <param name="DilutionFactor">El "multiplicar por" de una dilución manual (D8); null si no hay.</param>
/// <param name="ManualValueText">El valor de una corrección, tal como lo tipeó el operador; null si no hay.</param>
/// <param name="ManualValue">Ese mismo valor como número exacto.</param>
public sealed record ResultValueState(decimal? DilutionFactor, string? ManualValueText, decimal? ManualValue, bool IsDoubtful)
{
    /// <summary>El valor tal como lo mandó el equipo: es el estado de un resultado sin versiones.</summary>
    public static ResultValueState Original { get; } = new(null, null, null, false);

    /// <summary>Si el valor que se muestra difiere del que mandó el equipo, o está marcado.</summary>
    public bool HasChanges => DilutionFactor is not null || ManualValue is not null || IsDoubtful;

    /// <summary>Un factor reemplaza a una corrección anterior: nunca se aplican las dos (D8).</summary>
    public ResultValueState WithFactor(decimal factor)
    {
        return this with { DilutionFactor = factor, ManualValueText = null, ManualValue = null };
    }

    /// <summary>Una corrección reemplaza al factor: el valor ya no se calcula.</summary>
    public ResultValueState WithCorrection(string typedText, decimal value)
    {
        return this with { DilutionFactor = null, ManualValueText = typedText, ManualValue = value };
    }

    public ResultValueState WithDoubtful(bool isDoubtful)
    {
        return this with { IsDoubtful = isDoubtful };
    }
}
