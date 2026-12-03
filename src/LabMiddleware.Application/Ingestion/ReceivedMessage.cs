using LabMiddleware.Application.Results;
using LabMiddleware.Domain.Samples;

namespace LabMiddleware.Application.Ingestion;

/// <summary>
/// Un registro del diario listo para guardar en la capa inmutable (doc 03 §3): los bytes tal como llegaron,
/// el ACK, los campos del encabezado y lo que salió de interpretarlo. Lo arma el adaptador del equipo.
/// </summary>
public sealed record ReceivedMessage
{
    /// <summary>Nombre del equipo, como en la tabla <c>device</c> (por ejemplo, "BS-200E").</summary>
    public required string DeviceName { get; init; }

    public required Guid ConnectionId { get; init; }

    public required string RemoteAddress { get; init; }

    public required int RemotePort { get; init; }

    /// <summary>Nombre del archivo del diario, sin la carpeta: la ruta depende de la PC (D29).</summary>
    public required string JournalFile { get; init; }

    /// <summary>Byte donde empieza el registro en el archivo. Con el equipo y el archivo, es la clave de idempotencia.</summary>
    public required long JournalOffset { get; init; }

    /// <summary>Hora del host al recibirlo, con milisegundos (R28).</summary>
    public required DateTimeOffset ReceivedAt { get; init; }

    /// <summary>"Message" o el tipo de pedazo (doc 04 §2.1), como figura en el diario.</summary>
    public required string RecordKind { get; init; }

    /// <summary>Los bytes exactos, con el marco (R8).</summary>
    public required byte[] Bytes { get; init; }

    /// <summary>El ACK que se mandó, con su marco; null si no se respondió (R10).</summary>
    public required byte[]? Ack { get; init; }

    /// <summary>MSH-9, por ejemplo "ORU^R01". Null si no se pudo leer el encabezado.</summary>
    public required string? MessageType { get; init; }

    /// <summary>MSH-10, el número de mensaje.</summary>
    public required string? MessageControlId { get; init; }

    /// <summary>MSH-7, la hora del equipo, sin convertir (R28).</summary>
    public required string? DeviceTimeText { get; init; }

    /// <summary>MSH-16: 0 paciente, 2 control (R14).</summary>
    public required string? ResultType { get; init; }

    public required ParseStatus ParseStatus { get; init; }

    /// <summary>Por qué no se pudo interpretar; null si <see cref="ParseStatus"/> no es Error.</summary>
    public required string? ParseError { get; init; }

    /// <summary>Llegada (reloj host) menos MSH-7 (reloj equipo), en segundos (R28). Null si MSH-7 no es una hora.</summary>
    public required decimal? ClockOffsetSeconds { get; init; }

    /// <summary>Resultados de paciente; vacío si es un control o no se pudo interpretar.</summary>
    public required IReadOnlyList<ReceivedPatientResult> PatientResults { get; init; }

    /// <summary>El control de calidad (R15), o null si no es un control.</summary>
    public required QualityControlResult? QualityControl { get; init; }
}

/// <summary>Un resultado de paciente con su identificación ya leída (protocolo, dilución, texto extra; doc 04 §4.1).</summary>
public sealed record ReceivedPatientResult(PatientResult Result, SampleIdentification Identification);
