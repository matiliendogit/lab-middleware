namespace LabMiddleware.Persistence.Entities;

/// <summary>Estado de un caso de revisión.</summary>
public enum ReviewCaseStatus
{
    /// <summary>Espera una decisión del operador.</summary>
    Open,

    /// <summary>El operador decidió (H9, H10).</summary>
    Resolved,

    /// <summary>El operador lo descartó (por ejemplo, una muestra de prueba). Queda registrado.</summary>
    Discarded,

    /// <summary>Lo cerró el sistema porque cambió lo que lo causó, por ejemplo, llegó el protocolo que faltaba (H8b).</summary>
    Superseded,
}

/// <summary>
/// Algo que espera una decisión humana (doc 03 <c>caso_revision</c>). Se refiere a un protocolo, a un PDF, o a los
/// dos; las referencias a resultados y muestras llegan en H8b. Nunca se borra desde la aplicación.
/// </summary>
public sealed class ReviewCase
{
    public long Id { get; set; }

    /// <summary>El tipo, por nombre (ReviewCaseType).</summary>
    public required string Type { get; set; }

    /// <summary>Por qué, en texto para el operador.</summary>
    public required string Reason { get; set; }

    /// <summary>
    /// Tipo y referencias en un solo texto ("PdfRejected:pdf=12"). No puede haber dos casos abiertos con la misma clave:
    /// así, volver a procesar no abre el mismo caso dos veces.
    /// </summary>
    public required string SubjectKey { get; set; }

    public long? ProtocolId { get; set; }

    public long? PdfDocumentId { get; set; }

    public ReviewCaseStatus Status { get; set; }

    /// <summary>"System" si lo abrió el cruce. El operador es opcional (D12) y llega en H9.</summary>
    public required string OpenedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ClosedAt { get; set; }
}
