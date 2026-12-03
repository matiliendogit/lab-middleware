using LabMiddleware.Application.Results;
using LabMiddleware.Instruments.Bs200e.Acknowledgement;

namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Resultado de interpretar un mensaje del BS-200E. Es uno de tres casos:
/// <see cref="PatientResultMessage"/>, <see cref="QualityControlMessage"/> o <see cref="UninterpretableMessage"/>.
/// </summary>
public abstract record ParsedMessage;

/// <summary>Mensaje de paciente (MSH-16 = 0): un resultado por cada OBX (doc 04 §4, paso 7).</summary>
/// <param name="MessageTime">MSH-7 convertida; null si no es una hora válida.</param>
public sealed record PatientResultMessage(
    MshHeader Header,
    DateTime? MessageTime,
    IReadOnlyList<PatientResult> Results) : ParsedMessage;

/// <summary>Mensaje de control de calidad (MSH-16 = 2). Nunca se asigna a un protocolo (R15).</summary>
public sealed record QualityControlMessage(
    MshHeader Header,
    QualityControlResult Control) : ParsedMessage;

/// <summary>Mensaje que no se pudo interpretar. <paramref name="Header"/> es null si ni siquiera había MSH.</summary>
public sealed record UninterpretableMessage(
    MshHeader? Header,
    UninterpretableReason Reason) : ParsedMessage;
