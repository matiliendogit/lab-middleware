using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Persistence.Entities;

/// <summary>Una determinación pedida por un protocolo (doc 03 <c>determinacion</c>), en el orden de la hoja.</summary>
public sealed class ProtocolDetermination
{
    public long Id { get; set; }

    public long ProtocolId { get; set; }

    /// <summary>Código de la práctica del PDF, como texto exacto (05, 001).</summary>
    public required string PracticeCode { get; set; }

    /// <summary>Nombre de la práctica tal como figura en el PDF.</summary>
    public required string PracticeName { get; set; }

    /// <summary>Ítem del panel (GOT); null en una práctica simple o en un panel sin ítems conocidos.</summary>
    public string? PanelItem { get; set; }

    /// <summary>Orden del PDF y, dentro de un panel, del catálogo (doc 07 §3.3).</summary>
    public int ItemOrder { get; set; }

    public DeterminationState State { get; set; }

    /// <summary>
    /// Cuál de sus resultados va a la hoja cuando tiene varios (R18; doc 03 <c>asignacion.elegido</c>). Es uno por
    /// determinación, así que va acá. Null mientras el operador no elige.
    /// </summary>
    public long? ChosenResultId { get; set; }

    /// <summary>La versión de la fila (xmin de PostgreSQL): si cambió desde que la vio el operador, hay conflicto.</summary>
    public uint Version { get; set; }
}
