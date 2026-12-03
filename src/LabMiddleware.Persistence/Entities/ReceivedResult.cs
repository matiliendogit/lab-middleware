using LabMiddleware.Application.Results;

namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Un resultado de paciente tal como llegó, uno por OBX (doc 03, <c>resultado_recibido</c>).
/// Es inmutable: lo que el operador cambia va a la capa de interpretación (H9).
/// </summary>
public sealed class ReceivedResult
{
    public long Id { get; set; }

    public long RawMessageId { get; set; }

    public int DeviceId { get; set; }

    // Identificación de la muestra: PID-5 completo y lo que se leyó de él (doc 04 §4.1).

    public required string SampleIdentificationText { get; set; }

    /// <summary>Primer protocolo leído; null si PID-5 no empieza con un número (R20).</summary>
    public string? ProtocolNumber { get; set; }

    /// <summary>Todos los protocolos leídos (167604/5 da dos, D26). Vacío si no hay ninguno.</summary>
    public required string[] ProtocolCandidates { get; set; }

    public string? DilutionText { get; set; }

    /// <summary>El N de "DIL 1/N": solo una propuesta, no se aplica hasta que el operador confirma (D25).</summary>
    public int? ProposedDilutionFactor { get; set; }

    public required string ExtraText { get; set; }

    /// <summary>Por qué la identificación va a revisión (H8). Vacío si se entendió todo.</summary>
    public required string[] SampleIdentificationIssues { get; set; }

    // Muestra (OBR) y resultado (OBX), como texto tal como llegaron.

    public required string BarcodeText { get; set; }

    public required string SampleNumber { get; set; }

    public bool IsUrgent { get; set; }

    public required string SampleTimeText { get; set; }

    public required string SampleType { get; set; }

    public required string ValueType { get; set; }

    /// <summary>Código de la prueba como texto exacto: 015 no es 15 (regla 8).</summary>
    public required string TestCode { get; set; }

    public required string TestName { get; set; }

    public required string ValueText { get; set; }

    /// <summary>Conversión exacta del valor (R23, R24); null si no es un número.</summary>
    public decimal? ValueDecimal { get; set; }

    public required string Unit { get; set; }

    public required string ReferenceRange { get; set; }

    public required string Flag { get; set; }

    public required string ResultStatus { get; set; }

    public required string OriginalResultText { get; set; }

    public required string ResultTimeText { get; set; }

    public AutomaticDilution AutomaticDilution { get; set; }

    /// <summary>Llegada menos MSH-7, en segundos (R28).</summary>
    public decimal? ClockOffsetSeconds { get; set; }

    /// <summary>Lo que no se entendió del resultado (doc 04 §4.2). Vacío si todo estuvo bien.</summary>
    public required string[] ParseIssues { get; set; }
}
