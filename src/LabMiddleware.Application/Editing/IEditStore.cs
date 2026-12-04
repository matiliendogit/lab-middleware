namespace LabMiddleware.Application.Editing;

/// <summary>
/// El acceso a datos de las acciones del operador (H9). Las lecturas devuelven el estado con sus versiones; la
/// escritura guarda todo junto y avisa si otro puesto cambió lo mismo antes (escenario 11).
/// </summary>
public interface IEditStore
{
    /// <summary>Los resultados con esos ids que existen, con el estado vigente de su valor.</summary>
    Task<IReadOnlyList<EditableResult>> GetResultsAsync(IReadOnlyList<long> resultIds, CancellationToken cancellationToken);

    /// <summary>La determinación con sus resultados vigentes y sus casos abiertos, o null si no existe.</summary>
    Task<DeterminationForReview?> GetDeterminationAsync(long determinationId, CancellationToken cancellationToken);

    /// <summary>El caso, o null si no existe.</summary>
    Task<CaseInfo?> GetCaseAsync(long caseId, CancellationToken cancellationToken);

    /// <summary>Los casos abiertos de esas determinaciones.</summary>
    Task<IReadOnlyList<CaseInfo>> GetOpenDeterminationCasesAsync(IReadOnlyList<long> determinationIds, CancellationToken cancellationToken);

    /// <summary>Las calculadas por el equipo asignadas en esos protocolos (para avisar si cambió un operando).</summary>
    Task<IReadOnlyList<AssignedCalculatedResult>> GetAssignedCalculatedResultsAsync(IReadOnlyList<long> protocolIds, CancellationToken cancellationToken);

    /// <summary>Los casos abiertos sobre esos resultados (no los de su muestra ni los de su determinación).</summary>
    Task<IReadOnlyList<CaseInfo>> GetOpenResultCasesAsync(IReadOnlyList<long> resultIds, CancellationToken cancellationToken);

    /// <summary>La muestra con sus resultados y sus casos abiertos, o null si no existe.</summary>
    Task<SampleInfo?> GetSampleAsync(long sampleId, CancellationToken cancellationToken);

    /// <summary>El protocolo con su versión y sus asignaciones vigentes, o null si no existe.</summary>
    Task<ProtocolInfo?> GetProtocolAsync(long protocolId, CancellationToken cancellationToken);

    /// <summary>Si ya hay un protocolo con ese número vigente (D27).</summary>
    Task<bool> ProtocolNumberExistsAsync(string number, CancellationToken cancellationToken);

    /// <summary>Las versiones del valor de un resultado, de la primera a la última.</summary>
    Task<IReadOnlyList<ValueVersionView>> GetValueHistoryAsync(long resultId, CancellationToken cancellationToken);

    /// <summary>
    /// Guarda todos los cambios en una transacción, a nombre de <paramref name="who"/>. Devuelve false, sin guardar
    /// nada, si algo cambió desde que lo vio el operador.
    /// </summary>
    Task<bool> SaveAsync(EditChanges changes, OperatorContext who, CancellationToken cancellationToken);
}
