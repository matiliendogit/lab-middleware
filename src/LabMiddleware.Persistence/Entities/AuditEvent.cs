namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Un evento de auditoría (doc 03 §5; R37): qué cambió, cuándo, el antes y el después. Solo se agregan. Sin operador
/// identificado dice qué y cuándo, no quién (D12).
/// </summary>
public sealed class AuditEvent
{
    public long Id { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    /// <summary>La acción, por ejemplo "ValueManualDilution" o "ChooseResult".</summary>
    public required string Action { get; set; }

    /// <summary>Sobre qué tabla: "ReceivedResult", "ProtocolDetermination", "ReviewCase"…</summary>
    public required string EntityType { get; set; }

    public long EntityId { get; set; }

    public string? BeforeJson { get; set; }

    public string? AfterJson { get; set; }

    /// <summary>"Operator" o "System".</summary>
    public required string Origin { get; set; }

    public string? Operator { get; set; }

    public string? Workstation { get; set; }
}
