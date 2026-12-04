namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Por qué un mensaje no se pudo interpretar. Los bytes ya están guardados; el mensaje va a revisión (doc 04 §3).
/// </summary>
public enum UninterpretableReason
{
    /// <summary>No empieza con un segmento MSH.</summary>
    MissingHeader,

    /// <summary>MSH-9 no es ORU^R01 (R10).</summary>
    NotAResultMessage,

    /// <summary>MSH-16 no es 0 (paciente) ni 2 (control). Doc 04 §4, paso 5.</summary>
    UnknownResultType,

    /// <summary>Mensaje de paciente sin ningún OBX: no trae resultado.</summary>
    PatientMessageWithoutResult,

    /// <summary>Mensaje de control sin OBR: no trae resultado.</summary>
    QualityControlWithoutResult,
}
