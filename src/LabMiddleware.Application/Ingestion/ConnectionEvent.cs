namespace LabMiddleware.Application.Ingestion;

/// <summary>Apertura o cierre de una conexión del equipo, tal como quedó en el diario (R3).</summary>
/// <param name="At">Hora del host en que se abrió o se cerró.</param>
/// <param name="CloseReason">Motivo del cierre (doc 04 §1); null en una apertura.</param>
public sealed record ConnectionEvent(
    string DeviceName,
    Guid ConnectionId,
    string RemoteAddress,
    int RemotePort,
    DateTimeOffset At,
    string? CloseReason);
