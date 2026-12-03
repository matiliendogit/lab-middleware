using LabMiddleware.Domain.Protocols;
using LabMiddleware.Domain.Samples;

namespace LabMiddleware.Domain.Cross;

/// <summary>Un resultado recibido que todavía no tiene asignación ni caso abierto: lo que el cruce necesita saber.</summary>
/// <param name="HasParseIssues">Si el valor u otro campo no se entendió (doc 04 §4.2).</param>
/// <param name="IsRetransmission">Si los bytes del mensaje son iguales a otro del mismo día (doc 04 §4.4).</param>
/// <param name="ReceivedAt">Llegada, reloj del host: cuenta para la espera del protocolo.</param>
public sealed record ResultToCross(
    long ResultId,
    string TestCode,
    SampleIdentification Identification,
    bool HasParseIssues,
    bool IsRetransmission,
    DateTimeOffset ReceivedAt);

/// <summary>Un resultado ya asignado a una determinación.</summary>
/// <param name="IsManualDilution">Si viene de una muestra con DIL 1/N (D25): se prefiere al elegir entre varios (D33).</param>
public sealed record AssignedResult(long ResultId, bool IsManualDilution);

/// <summary>Una determinación de un protocolo candidato, con los resultados que ya tiene asignados.</summary>
public sealed record CandidateDetermination(
    long Id,
    string PracticeCode,
    string? PanelItem,
    DeterminationState State,
    IReadOnlyList<AssignedResult> AssignedResults);

/// <summary>Un protocolo cuyo número aparece en el PID-5 del resultado.</summary>
public sealed record CandidateProtocol(long Id, string Number, IReadOnlyList<CandidateDetermination> Determinations);
