using LabMiddleware.Domain.Cross;

namespace LabMiddleware.Application.Cross;

/// <summary>
/// El acceso a datos que necesita el cruce (doc 06). La base es la cola: cada vuelta pregunta qué quedó pendiente.
/// Todas las operaciones se pueden repetir sin efecto, así un corte a mitad de una vuelta no deja nada duplicado.
/// </summary>
public interface ICrossStore
{
    /// <summary>El catálogo de prácticas y el mapeo de pruebas.</summary>
    Task<Catalogs> LoadCatalogsAsync(CancellationToken cancellationToken);

    // ---- Protocolos (H8a) ----

    /// <summary>Los PDF que todavía no tienen protocolo ni caso, del más viejo al más nuevo.</summary>
    Task<IReadOnlyList<PdfToProcess>> GetUnprocessedPdfsAsync(CancellationToken cancellationToken);

    /// <summary>El protocolo con ese número, o null. El número es único y no se reinicia (D27).</summary>
    Task<ExistingProtocol?> FindProtocolAsync(string protocolNumber, CancellationToken cancellationToken);

    /// <summary>Crea el protocolo, sus determinaciones, su relación con el PDF y sus casos, todo junto.</summary>
    Task CreateProtocolAsync(NewProtocol protocol, CancellationToken cancellationToken);

    /// <summary>Registra otra impresión de un protocolo y, si cambió el pedido, su caso. Todo junto.</summary>
    Task RegisterReprintAsync(long pdfDocumentId, long protocolId, ProtocolDocumentRelation relation, NewReviewCase? caseToOpen, CancellationToken cancellationToken);

    /// <summary>Abre un caso, si no hay ya uno abierto igual.</summary>
    Task OpenCaseAsync(NewReviewCase reviewCase, CancellationToken cancellationToken);

    // ---- Mensajes y muestras (H8b) ----

    /// <summary>Los mensajes que no se pudieron interpretar y todavía no tienen su caso.</summary>
    Task<IReadOnlyList<long>> GetUninterpretedMessagesWithoutCaseAsync(CancellationToken cancellationToken);

    /// <summary>Los resultados que todavía no están en ninguna muestra, en orden de llegada.</summary>
    Task<IReadOnlyList<UngroupedResult>> GetUngroupedResultsAsync(CancellationToken cancellationToken);

    /// <summary>La muestra con exactamente esa clave (R21), o null.</summary>
    Task<long?> FindSampleAsync(SampleKey sample, CancellationToken cancellationToken);

    /// <summary>Las muestras del mismo equipo con ese número de muestra (OBR-3).</summary>
    Task<IReadOnlyList<SampleKey>> GetSamplesWithNumberAsync(int deviceId, string sampleNumber, CancellationToken cancellationToken);

    /// <summary>Crea la muestra y abre sus casos (referidos a la muestra nueva), todo junto. Devuelve su id.</summary>
    Task<long> CreateSampleAsync(SampleKey sample, IReadOnlyList<NewReviewCase> casesToOpen, CancellationToken cancellationToken);

    /// <summary>Pone el resultado en la muestra. Si ya estaba, no hace nada.</summary>
    Task LinkResultToSampleAsync(long resultId, long sampleId, CancellationToken cancellationToken);

    // ---- Cruce de resultados (H8b) ----

    /// <summary>
    /// Cierra como Superseded los casos "protocolo no encontrado" y "varios protocolos" que abrió el sistema, si
    /// después apareció alguno de sus protocolos. Así esos resultados vuelven a cruzarse (R16).
    /// </summary>
    Task SupersedeCasesWithNewProtocolsAsync(CancellationToken cancellationToken);

    /// <summary>Los resultados agrupados sin asignación vigente y sin caso abierto propio ni de su muestra.</summary>
    Task<IReadOnlyList<ResultToCross>> GetPendingResultsAsync(CancellationToken cancellationToken);

    /// <summary>Esos resultados como los ve el cruce, estén pendientes o no (para la asignación a mano, H9b).</summary>
    Task<IReadOnlyList<ResultToCross>> GetResultsToCrossAsync(IReadOnlyList<long> resultIds, CancellationToken cancellationToken);

    /// <summary>Los protocolos existentes con esos números, en el mismo orden, con sus determinaciones y asignaciones.</summary>
    Task<IReadOnlyList<CandidateProtocol>> GetCandidateProtocolsAsync(IReadOnlyList<string> protocolNumbers, CancellationToken cancellationToken);

    /// <summary>
    /// Los números de todos los protocolos, para sugerir los parecidos (doc 06 §4). Son pocos: la purga (H12)
    /// deja solo los de la ventana de retención.
    /// </summary>
    Task<IReadOnlyList<string>> GetProtocolNumbersAsync(CancellationToken cancellationToken);

    /// <summary>Asigna el resultado, cambia el estado de la determinación y abre o actualiza su caso, todo junto.</summary>
    Task AssignAsync(long resultId, AssignResult assignment, CancellationToken cancellationToken);
}
