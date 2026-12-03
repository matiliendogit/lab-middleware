using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Domain.Cross;

/// <summary>
/// Lo que se le propone al operador en un caso. Nunca se aplica solo (D30): es una sugerencia.
/// </summary>
/// <param name="ProtocolNumbers">Protocolos propuestos.</param>
/// <param name="PreselectedProtocolNumber">El que se propone primero, si hay uno solo claro (D26).</param>
/// <param name="SimilarTestCode">Un código mapeado que difiere solo en ceros a la izquierda (doc 09 §3.2).</param>
/// <param name="ResultIds">Los resultados en juego, en un duplicado.</param>
/// <param name="PreselectedResultId">El resultado que se propone elegir (D25, D33); null si no hay uno claro.</param>
/// <param name="Suggestions">Protocolos con número parecido, ordenados y con sus motivos (doc 06 §4).</param>
public sealed record CaseProposal(
    IReadOnlyList<string> ProtocolNumbers,
    string? PreselectedProtocolNumber = null,
    string? SimilarTestCode = null,
    IReadOnlyList<long>? ResultIds = null,
    long? PreselectedResultId = null,
    IReadOnlyList<ProtocolSuggestion>? Suggestions = null)
{
    public static CaseProposal None { get; } = new([]);
}

/// <summary>Qué hace el cruce con un resultado: esperar, abrir un caso o asignarlo.</summary>
public abstract record CrossDecision;

/// <summary>Su protocolo todavía no llegó: se espera, sin hacer nada (doc 06 §3).</summary>
public sealed record AwaitProtocol : CrossDecision;

/// <summary>No se asigna: se abre un caso sobre el resultado, con lo que se propone.</summary>
public sealed record OpenResultCase(ReviewCaseType Type, string Reason, CaseProposal Proposal) : CrossDecision;

/// <summary>
/// Se asigna a la determinación. Si además hay algo para confirmar (un duplicado, una dilución), va el caso sobre la
/// determinación y queda en revisión: en la hoja figura pendiente hasta que el operador decida.
/// </summary>
public sealed record AssignResult(
    long DeterminationId,
    string Rule,
    DeterminationState NewState,
    DeterminationCase? Case) : CrossDecision;

/// <summary>Un caso sobre una determinación: duplicado (R18) o dilución a confirmar (D25).</summary>
public sealed record DeterminationCase(ReviewCaseType Type, string Reason, CaseProposal Proposal);
