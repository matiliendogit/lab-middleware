namespace LabMiddleware.Application.Cross;

/// <summary>
/// El acceso a datos que necesita el cruce (doc 06). La base es la cola: cada vuelta pregunta qué quedó pendiente.
/// Todas las operaciones se pueden repetir sin efecto, así un corte a mitad de una vuelta no deja nada duplicado.
/// </summary>
public interface ICrossStore
{
    /// <summary>El catálogo de prácticas y el mapeo de pruebas.</summary>
    Task<Catalogs> LoadCatalogsAsync(CancellationToken cancellationToken);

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
}
