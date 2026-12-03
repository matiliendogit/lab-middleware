namespace LabMiddleware.Application.Orders;

/// <summary>Cómo quedó un PDF leído de la carpeta (doc 03 <c>documento_pdf.estado</c>).</summary>
public enum ReceivedPdfStatus
{
    /// <summary>Se leyó y pasó la validación: tiene su pedido.</summary>
    Accepted,

    /// <summary>No se pudo leer o no pasó la validación. No crea un protocolo; va a revisión (H8) con su motivo.</summary>
    Rejected,
}

/// <summary>
/// Un PDF de protocolo tomado de la carpeta compartida, listo para guardar en la capa inmutable
/// (doc 03 <c>documento_pdf</c>). Lo arma el sondeo de la carpeta; el pedido lo usa el cruce (H8).
/// </summary>
public sealed record ReceivedPdf
{
    /// <summary>Nombre del archivo en la carpeta. Lo tipea una persona: no se usa como dato (doc 05 §1).</summary>
    public required string FileName { get; init; }

    /// <summary>Ruta completa en la carpeta compartida, tal como se leyó.</summary>
    public required string OriginalPath { get; init; }

    /// <summary>SHA-256 del contenido: un mismo archivo copiado o renombrado se guarda una sola vez (D17).</summary>
    public required byte[] Sha256 { get; init; }

    public required long SizeBytes { get; init; }

    /// <summary>Fecha de modificación del archivo, del sistema de archivos.</summary>
    public required DateTimeOffset ModifiedAt { get; init; }

    /// <summary>Cuándo lo procesó el middleware (reloj del host).</summary>
    public required DateTimeOffset DetectedAt { get; init; }

    /// <summary>Dónde quedó la copia, relativa a la carpeta de copias (D29): <c>AAAA-MM-DD/hash.pdf</c>.</summary>
    public required string CopyPath { get; init; }

    public required ReceivedPdfStatus Status { get; init; }

    /// <summary>Motivos del rechazo, por nombre (doc 05 §4). Vacío si se aceptó.</summary>
    public required IReadOnlyList<string> RejectionReasons { get; init; }

    /// <summary>Si no se pudo abrir el PDF, el mensaje del lector; si no, null.</summary>
    public required string? RejectionDetail { get; init; }

    /// <summary>Avisos que no rechazan (otro número en el nombre, varias páginas), por nombre.</summary>
    public required IReadOnlyList<string> Warnings { get; init; }

    /// <summary>El pedido leído; null si se rechazó.</summary>
    public required ProtocolOrder? Order { get; init; }
}
