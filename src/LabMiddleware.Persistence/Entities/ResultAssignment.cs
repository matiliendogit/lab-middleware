namespace LabMiddleware.Persistence.Entities;

/// <summary>De dónde salió una asignación.</summary>
public enum AssignmentOrigin
{
    /// <summary>La hizo el cruce: coincidencia exacta y única (D30).</summary>
    Automatic,

    /// <summary>La hizo un operador (H9, H10).</summary>
    Manual,
}

/// <summary>
/// Un resultado asignado a una determinación (doc 03 <c>asignacion</c>). Nunca se edita: para cambiarla se crea otra
/// y la anterior queda no vigente (H9). Solo una vigente por resultado.
/// </summary>
public sealed class ResultAssignment
{
    public long Id { get; set; }

    public long ReceivedResultId { get; set; }

    public long ProtocolDeterminationId { get; set; }

    public AssignmentOrigin Origin { get; set; }

    /// <summary>Qué regla la produjo, para explicar por qué (doc 03).</summary>
    public required string Rule { get; set; }

    public bool IsCurrent { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
