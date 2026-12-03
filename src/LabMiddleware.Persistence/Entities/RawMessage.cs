using LabMiddleware.Application.Ingestion;

namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Un registro del diario guardado en la base, con sus bytes exactos (R8; doc 03, <c>mensaje_crudo</c>).
/// Es inmutable: el rol de aplicación solo puede insertarlo.
/// </summary>
public sealed class RawMessage
{
    public long Id { get; set; }

    public int DeviceId { get; set; }

    public Guid ConnectionId { get; set; }

    /// <summary>Nombre del archivo del diario, sin la carpeta (D29).</summary>
    public required string JournalFile { get; set; }

    /// <summary>Byte donde empieza el registro. Equipo, archivo y posición no se repiten (idempotencia).</summary>
    public long JournalOffset { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    /// <summary>"Message" o el tipo de pedazo (doc 04 §2.1).</summary>
    public required string RecordKind { get; set; }

    public required byte[] Bytes { get; set; }

    /// <summary>Para detectar retransmisiones (doc 04 §4.4).</summary>
    public required byte[] Sha256 { get; set; }

    /// <summary>El ACK que se mandó; null si no se respondió (R10).</summary>
    public byte[]? AckBytes { get; set; }

    public string? MessageType { get; set; }

    public string? MessageControlId { get; set; }

    public string? DeviceTimeText { get; set; }

    public string? ResultType { get; set; }

    public ParseStatus ParseStatus { get; set; }

    public string? ParseError { get; set; }

    public List<ReceivedResult> Results { get; set; } = [];

    public ReceivedQualityControl? QualityControl { get; set; }
}
