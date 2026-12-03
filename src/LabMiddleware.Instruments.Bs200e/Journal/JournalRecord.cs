using LabMiddleware.Instruments.Bs200e.Framing;

namespace LabMiddleware.Instruments.Bs200e.Journal;

/// <summary>
/// Un registro del diario: los bytes exactos de un mensaje o de un pedazo, tal como llegaron (R8),
/// con cuándo y por dónde llegaron (doc 04 §2.2).
/// </summary>
/// <param name="ReceivedAt">Hora del host al recibirlo, con milisegundos y zona horaria.</param>
/// <param name="ConnectionId">Identifica la conexión TCP por la que llegó.</param>
/// <param name="RemoteAddress">IP del equipo.</param>
/// <param name="RemotePort">Puerto del equipo.</param>
/// <param name="Kind">Mensaje completo o tipo de pedazo (doc 04 §2.1).</param>
/// <param name="Bytes">Los bytes exactos, con el marco. En el archivo van en base64.</param>
public sealed record JournalRecord(
    DateTimeOffset ReceivedAt,
    Guid ConnectionId,
    string RemoteAddress,
    int RemotePort,
    MllpChunkKind Kind,
    byte[] Bytes);

/// <summary>Dónde quedó un registro: archivo y byte donde empieza su línea. Es la clave de idempotencia de H5.</summary>
public sealed record JournalPosition(string FilePath, long Offset);
