namespace LabMiddleware.Domain.Catalog;

/// <summary>Qué es una prueba del equipo (doc 03 <c>mapeo_prueba.tipo_prueba</c>; doc 09 §1).</summary>
public enum TestKind
{
    /// <summary>El equipo la mide.</summary>
    Measured,

    /// <summary>La calcula el equipo con otras pruebas (D23). El middleware no calcula nada.</summary>
    CalculatedByDevice,

    /// <summary>Un dato que el operador tipea en el equipo, como la diuresis del clearance.</summary>
    TypedInDevice,

    /// <summary>No se sabe todavía (por ejemplo, Prot 24 hs). No se adivina.</summary>
    Unknown,
}
