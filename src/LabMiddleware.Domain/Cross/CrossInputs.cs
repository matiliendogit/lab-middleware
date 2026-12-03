using LabMiddleware.Domain.Protocols;
using LabMiddleware.Domain.Samples;

namespace LabMiddleware.Domain.Cross;

/// <summary>El valor de otra prueba de la misma muestra (para los criterios de las calculadas, doc 06 §6bis).</summary>
public sealed record SampleValue(string TestCode, decimal? Value, string Unit);

/// <summary>Un resultado recibido que todavía no tiene asignación ni caso abierto: lo que el cruce necesita saber.</summary>
/// <param name="HasParseIssues">Si el valor u otro campo no se entendió (doc 04 §4.2).</param>
/// <param name="IsRetransmission">Si los bytes del mensaje son iguales a otro del mismo día (doc 04 §4.4).</param>
/// <param name="ReceivedAt">Llegada, reloj del host: cuenta para la espera del protocolo.</param>
/// <param name="ValueDecimal">El valor como número exacto; null si no es numérico.</param>
/// <param name="Unit">La unidad que mandó el equipo (OBX-6).</param>
/// <param name="SampleValues">Los otros resultados de la misma muestra.</param>
public sealed record ResultToCross(
    long ResultId,
    string TestCode,
    SampleIdentification Identification,
    bool HasParseIssues,
    bool IsRetransmission,
    DateTimeOffset ReceivedAt,
    decimal? ValueDecimal,
    string Unit,
    IReadOnlyList<SampleValue> SampleValues);

/// <summary>Un resultado ya asignado a una determinación.</summary>
/// <param name="IsManualDilution">Si viene de una muestra con DIL 1/N (D25): se prefiere al elegir entre varios (D33).</param>
/// <param name="TestCode">El código de la prueba: dice si es medida o calculada (doc 06 §6bis, LDL).</param>
public sealed record AssignedResult(long ResultId, bool IsManualDilution, string TestCode);

/// <summary>Una determinación de un protocolo candidato, con los resultados que ya tiene asignados.</summary>
public sealed record CandidateDetermination(
    long Id,
    string PracticeCode,
    string? PanelItem,
    DeterminationState State,
    IReadOnlyList<AssignedResult> AssignedResults);

/// <summary>Un protocolo cuyo número aparece en el PID-5 del resultado (o parecido, para sugerir).</summary>
/// <param name="PatientName">El paciente del PDF, para comparar con el texto extra del PID-5 (doc 06 §2.5).</param>
public sealed record CandidateProtocol(long Id, string Number, string PatientName, IReadOnlyList<CandidateDetermination> Determinations);
