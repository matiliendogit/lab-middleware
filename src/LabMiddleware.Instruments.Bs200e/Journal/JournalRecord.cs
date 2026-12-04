namespace LabMiddleware.Instruments.Bs200e.Journal;

/// <summary>
/// Un registro del diario (doc 04 §2.2): los bytes exactos de un mensaje o de un pedazo, tal como llegaron (R8),
/// con cuándo y por dónde llegaron y el ACK que se mandó; o la apertura o el cierre de una conexión (R3).
/// </summary>
/// <param name="ReceivedAt">Hora del host al recibirlo (o al abrir o cerrar la conexión), con milisegundos y zona.</param>
/// <param name="ConnectionId">Identifica la conexión TCP por la que llegó.</param>
/// <param name="RemoteAddress">IP del equipo.</param>
/// <param name="RemotePort">Puerto del equipo.</param>
/// <param name="Kind">Mensaje, tipo de pedazo o evento de conexión.</param>
/// <param name="Bytes">Los bytes exactos, con el marco; vacío en un evento de conexión. En el archivo van en base64.</param>
/// <param name="Ack">
/// El ACK que se mandó, con su marco; null si no correspondía responder (R10). Decisión de MATI (03/12): se arma antes
/// de guardar y va en el mismo registro, así llega a la base aunque el proceso se corte justo después del ACK.
/// </param>
/// <param name="CloseReason">Motivo del cierre (doc 04 §1); solo en <see cref="JournalRecordKind.ConnectionClosed"/>.</param>
public sealed record JournalRecord(
    DateTimeOffset ReceivedAt,
    Guid ConnectionId,
    string RemoteAddress,
    int RemotePort,
    JournalRecordKind Kind,
    byte[] Bytes,
    byte[]? Ack = null,
    string? CloseReason = null);

/// <summary>Dónde quedó un registro: archivo y byte donde empieza su línea. Es la clave de idempotencia de la ingesta.</summary>
public sealed record JournalPosition(string FilePath, long Offset);
