namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Una versión del valor de un resultado (doc 03 <c>valor_interpretado</c>). Solo se agregan: la vigente es la de
/// número más alto, y el valor recibido nunca cambia (regla 5 de CLAUDE.md). Si un resultado no tiene versiones, se
/// muestra lo que mandó el equipo.
/// </summary>
public sealed class ResultValueVersion
{
    public long Id { get; set; }

    public long ReceivedResultId { get; set; }

    /// <summary>1, 2, 3… por resultado. Único con el resultado: dos puestos no pueden guardar la misma (escenario 11).</summary>
    public int VersionNumber { get; set; }

    /// <summary>El motivo (EditReason), por nombre.</summary>
    public required string Reason { get; set; }

    /// <summary>El "multiplicar por" de una dilución manual (D8); null si no hay.</summary>
    public decimal? DilutionFactor { get; set; }

    /// <summary>El valor de una corrección, tal como lo tipeó el operador.</summary>
    public string? ManualValueText { get; set; }

    public decimal? ManualValue { get; set; }

    /// <summary>El valor que quedó en esta versión (calculado o corregido), sin redondear; null si no es un número.</summary>
    public decimal? DisplayedValue { get; set; }

    public bool IsDoubtful { get; set; }

    public string? Note { get; set; }

    /// <summary>Opcional (D12).</summary>
    public string? Operator { get; set; }

    /// <summary>Desde qué puesto, opcional (doc 03 §5, [Propuesta]).</summary>
    public string? Workstation { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
