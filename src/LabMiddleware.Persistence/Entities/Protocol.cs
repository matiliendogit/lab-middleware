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

    public List<ProtocolDetermination> Determinations { get; set; } = [];
}
