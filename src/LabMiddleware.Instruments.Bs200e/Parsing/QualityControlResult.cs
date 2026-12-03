namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Un resultado de control de calidad. En estos mensajes el OBR cambia de significado (base §7),
/// por eso se lee aparte del de paciente (R14). Se guarda como llegó; media, desvío y resultado
/// también se convierten para poder mostrarlos con coma decimal.
/// </summary>
public sealed record QualityControlResult
{
    /// <summary>OBR-2: código de la prueba en el control. Puede no coincidir con el de pacientes (doc 09 §3.1).</summary>
    public required string TestCode { get; init; }

    /// <summary>OBR-3: nombre de la prueba.</summary>
    public required string TestName { get; init; }

    /// <summary>OBR-6: fecha y hora del control, como texto.</summary>
    public required string ControlTimeText { get; init; }

    /// <summary>OBR-13: nombre del control.</summary>
    public required string ControlName { get; init; }

    /// <summary>OBR-14: lote.</summary>
    public required string Lot { get; init; }

    /// <summary>OBR-15: vencimiento, como texto.</summary>
    public required string ExpirationText { get; init; }

    /// <summary>OBR-17: nivel.</summary>
    public required string Level { get; init; }

    /// <summary>OBR-18: media, como texto.</summary>
    public required string MeanText { get; init; }

    public required decimal? Mean { get; init; }

    /// <summary>OBR-19: desvío estándar, como texto.</summary>
    public required string StandardDeviationText { get; init; }

    public required decimal? StandardDeviation { get; init; }

    /// <summary>OBR-20: resultado, como texto.</summary>
    public required string ResultText { get; init; }

    public required decimal? Result { get; init; }

    /// <summary>OBR-21: unidad.</summary>
    public required string Unit { get; init; }
}
