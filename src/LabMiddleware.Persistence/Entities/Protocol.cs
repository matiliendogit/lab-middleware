namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Un protocolo virtual (doc 03 <c>protocolo</c>), creado desde el PDF que lo pidió. Capa de interpretación:
/// las ediciones llegan en H9, siempre dejando el original.
/// </summary>
public sealed class Protocol
{
    public long Id { get; set; }

    /// <summary>Único y no se reinicia (D27).</summary>
    public required string Number { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>Tal como figura (7:53AM): no se sabe qué hora es (doc 05 §2.2).</summary>
    public required string TimeText { get; set; }

    /// <summary>Nombre, edad, médico y obra social, en JSON. Nunca DNI ni saldo (decisión de MATI, 03/12).</summary>
    public required string PatientJson { get; set; }

    /// <summary>Renglón libre: ubicación u observación. Se muestra, no se interpreta.</summary>
    public required string[] FreeTextLines { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>El número con el que se creó (doc 03 <c>numero_original</c>). <see cref="Number"/> es el vigente (D6).</summary>
    public required string OriginalNumber { get; set; }

    /// <summary>
    /// Desde cuándo tiene el número vigente: al crearlo o al editarlo (escenario 10). Un caso "protocolo no
    /// encontrado" abierto antes de esto se vuelve a evaluar.
    /// </summary>
    public DateTimeOffset NumberSetAt { get; set; }

    public ProtocolOrigin Origin { get; set; }

    /// <summary>La versión de la fila (xmin de PostgreSQL): si cambió desde que la vio el operador, hay conflicto.</summary>
    public uint Version { get; set; }

    public List<ProtocolDetermination> Determinations { get; set; } = [];
}

/// <summary>De dónde salió un protocolo (doc 03 <c>origen</c>).</summary>
public enum ProtocolOrigin
{
    /// <summary>De un PDF de la carpeta compartida (H7).</summary>
    Pdf,

    /// <summary>Lo creó un operador porque el PDF no existe (H9b).</summary>
    Manual,
}
