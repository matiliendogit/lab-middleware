namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Algo de un resultado que no se entendió del todo. El resultado se guarda igual y va a revisión.
/// </summary>
public enum ParseIssue
{
    /// <summary>OBX-2 = NM pero OBX-5 no es un número (por ejemplo, "&lt;0.5" o vacío). Doc 04 §4.2.</summary>
    ValueNotNumeric,

    /// <summary>OBX-2 no es NM ni ST.</summary>
    UnknownValueType,

    /// <summary>OBR-5 no es Y, N ni vacío.</summary>
    UnexpectedUrgentValue,

    /// <summary>MSH-7 no es una hora válida.</summary>
    InvalidMessageTime,

    /// <summary>OBR-7 no es una hora válida.</summary>
    InvalidSampleTime,
}
