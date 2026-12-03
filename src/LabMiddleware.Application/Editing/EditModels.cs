using LabMiddleware.Application.Cross;
using LabMiddleware.Application.Orders;
using LabMiddleware.Application.Results;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Editing;
using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Application.Editing;

/// <summary>
/// Quién hace la acción. Los dos son opcionales: hoy no se identifica al operador (D12) y H10 decide si manda el
/// puesto (doc 03 §5, [Propuesta]).
/// </summary>
public sealed record OperatorContext(string? Operator = null, string? Workstation = null)
{
    public static OperatorContext Anonymous { get; } = new();
}

/// <summary>Cómo terminó una acción del operador.</summary>
public enum EditStatus
{
    /// <summary>Se guardó todo.</summary>
    Applied,

    /// <summary>Otro puesto cambió lo mismo antes: no se guardó nada y hay que volver a leer (H10 responde 409).</summary>
    Conflict,

    /// <summary>La acción no vale (por ejemplo, un factor sobre un texto): no se guardó nada.</summary>
    Rejected,
}

/// <param name="Message">Por qué no se aplicó, en texto para el operador; null si se aplicó.</param>
/// <param name="Warnings">Avisos de una acción aplicada, por ejemplo, el de la dilución automática.</param>
public sealed record EditOutcome(EditStatus Status, string? Message, IReadOnlyList<string> Warnings)
{
    public static EditOutcome Applied(IReadOnlyList<string> warnings)
    {
        return new EditOutcome(EditStatus.Applied, null, warnings);
    }

    public static EditOutcome Conflict(string message)
    {
        return new EditOutcome(EditStatus.Conflict, message, []);
    }

    public static EditOutcome Rejected(string message)
    {
        return new EditOutcome(EditStatus.Rejected, message, []);
    }
}

/// <summary>Un resultado que el operador quiere editar, con la versión de su valor que vio (0 si no tenía ninguna).</summary>
public sealed record ValueEdit(long ResultId, int ExpectedVersion);

/// <summary>A qué determinación está asignado un resultado (asignación vigente).</summary>
/// <param name="AssignmentId">La asignación vigente: es la versión que manda el operador al desasignar o reasignar.</param>
public sealed record AssignedTo(long AssignmentId, long DeterminationId, long ProtocolId, DeterminationKey Determination);

/// <summary>Un resultado recibido, con el estado vigente de su valor.</summary>
/// <param name="CurrentVersion">El número de la última versión de su valor; 0 si no tiene ninguna.</param>
/// <param name="Assignment">Su asignación vigente; null si no está asignado.</param>
public sealed record EditableResult(
    long ResultId,
    string TestCode,
    decimal? ValueDecimal,
    string ValueText,
    AutomaticDilution AutomaticDilution,
    string? DilutionText,
    int? ProposedDilutionFactor,
    int CurrentVersion,
    ResultValueState CurrentState,
    AssignedTo? Assignment);

/// <summary>Un caso de revisión, con la versión que vio el operador (H9a: concurrencia).</summary>
public sealed record CaseInfo(long Id, ReviewCaseType Type, bool IsOpen, uint Version, long? DeterminationId, CaseProposal? Proposal);

/// <summary>Una determinación con sus resultados vigentes y sus casos abiertos, para decidir en un duplicado.</summary>
public sealed record DeterminationForReview(
    long Id,
    uint Version,
    long? ChosenResultId,
    IReadOnlyList<EditableResult> Results,
    IReadOnlyList<CaseInfo> OpenCases);

/// <summary>Una calculada por el equipo asignada a una determinación (escenario 14: operando editado).</summary>
public sealed record AssignedCalculatedResult(long DeterminationId, long ProtocolId, string TestCode, string TestName);

/// <summary>Una versión del valor de un resultado, para el historial.</summary>
/// <param name="DisplayedValue">El valor que quedó en esa versión; null si el resultado no es un número.</param>
public sealed record ValueVersionView(
    int Number,
    EditReason Reason,
    ResultValueState State,
    decimal? DisplayedValue,
    string? Note,
    string? Operator,
    DateTimeOffset CreatedAt);

/// <summary>Una versión nueva del valor; <paramref name="PreviousVersion"/> es la que vio el operador.</summary>
public sealed record NewValueVersion(
    long ResultId,
    int PreviousVersion,
    EditReason Reason,
    ResultValueState State,
    decimal? DisplayedValue,
    string? Note);

/// <summary>El operador eligió qué resultado va a la hoja (R18).</summary>
public sealed record ChosenResult(long DeterminationId, uint ExpectedVersion, long ResultId);

/// <summary>Un caso que cierra el operador, con la versión que vio (null si lo cierra como consecuencia de otra acción).</summary>
/// <param name="IsDiscarded">Si se descarta (queda registrado y no se vuelve a cruzar) en vez de resolverse.</param>
public sealed record CaseToClose(long CaseId, uint? ExpectedVersion, string Resolution, bool IsDiscarded = false);

/// <summary>Una asignación hecha por el operador (H9b).</summary>
public sealed record NewManualAssignment(long ResultId, long DeterminationId, string Rule);

/// <summary>El caso que deja una asignación sobre su determinación (duplicado, dilución, criterio).</summary>
public sealed record DeterminationCaseToOpen(long DeterminationId, DeterminationCase Case);

/// <summary>Un cambio de los datos de un protocolo, con la versión que vio el operador. Null es "no cambia".</summary>
public sealed record ProtocolEdit(long ProtocolId, uint ExpectedVersion, string? NewNumber, OrderPatient? NewPatient);

/// <summary>Un protocolo creado a mano porque el PDF no existe (doc 06 §4; doc 05 §6).</summary>
public sealed record NewManualProtocol(
    string Number,
    DateOnly Date,
    OrderPatient Patient,
    IReadOnlyList<ExpandedDetermination> Determinations,
    IReadOnlyList<NewReviewCase> CasesToOpen);

/// <summary>Una asignación vigente de un protocolo, para el re-cruce al cambiar su número (escenario 10).</summary>
/// <param name="ProtocolCandidates">Los protocolos leídos del PID-5 del resultado.</param>
public sealed record ProtocolAssignment(long AssignmentId, long ResultId, long DeterminationId, bool IsAutomatic, IReadOnlyList<string> ProtocolCandidates);

/// <summary>Un protocolo con su versión y sus asignaciones vigentes.</summary>
public sealed record ProtocolInfo(long Id, string Number, uint Version, OrderPatient Patient, IReadOnlyList<ProtocolAssignment> Assignments);

/// <summary>Una muestra del equipo con sus resultados y los casos abiertos de la muestra.</summary>
public sealed record SampleInfo(long Id, IReadOnlyList<long> ResultIds, IReadOnlyList<CaseInfo> OpenCases);

/// <summary>Un evento de auditoría (doc 03 §5): qué cambió, sobre qué entidad, antes y después.</summary>
public sealed record AuditEntry(string Action, string EntityType, long EntityId, object? Before, object? After);

/// <summary>
/// Todo lo que cambia una acción del operador. El store lo guarda en una sola transacción, controlando las versiones
/// que vio el operador: o queda todo o no queda nada.
/// </summary>
public sealed class EditChanges
{
    public List<NewValueVersion> ValueVersions { get; } = [];

    public List<ChosenResult> ChosenResults { get; } = [];

    public List<CaseToClose> CasesToClose { get; } = [];

    public List<NewReviewCase> CasesToOpen { get; } = [];

    /// <summary>Asignaciones que dejan de estar vigentes (desasignar, reasignar, re-cruce). Nunca se borran.</summary>
    public List<long> AssignmentsToEnd { get; } = [];

    public List<NewManualAssignment> NewAssignments { get; } = [];

    public List<DeterminationCaseToOpen> DeterminationCasesToOpen { get; } = [];

    public ProtocolEdit? ProtocolEdit { get; set; }

    public NewManualProtocol? NewProtocol { get; set; }

    /// <summary>Determinaciones cuyo estado se recalcula al final, con <c>DeterminationStatus</c>.</summary>
    public HashSet<long> DeterminationsToRefresh { get; } = [];

    public List<AuditEntry> AuditEntries { get; } = [];
}
