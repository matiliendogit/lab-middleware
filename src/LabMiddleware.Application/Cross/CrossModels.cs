using LabMiddleware.Application.Orders;
using LabMiddleware.Domain.Catalog;
using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Application.Cross;

/// <summary>El catálogo de prácticas y el mapeo de pruebas, leídos juntos de la base.</summary>
public sealed record Catalogs(PracticeCatalog Practices, TestCatalog Tests);

/// <summary>Un PDF guardado que todavía no se convirtió en protocolo ni en caso.</summary>
/// <param name="Order">El pedido; null si el PDF se rechazó.</param>
public sealed record PdfToProcess(long PdfDocumentId, ReceivedPdfStatus Status, ProtocolOrder? Order, IReadOnlyList<string> RejectionReasons);

/// <summary>Un protocolo que ya existe, con el pedido del PDF que lo creó (para comparar reimpresiones).</summary>
public sealed record ExistingProtocol(long Id, ProtocolOrder SourceOrder);

/// <summary>
/// Un protocolo virtual por crear, con sus determinaciones y los casos que hay que abrir junto con él. Esos casos
/// quedan referidos al protocolo nuevo: la base completa la referencia al crearlo.
/// </summary>
public sealed record NewProtocol(
    long SourcePdfDocumentId,
    ProtocolOrder Order,
    IReadOnlyList<ExpandedDetermination> Determinations,
    IReadOnlyList<NewReviewCase> CasesToOpen);

/// <summary>Qué relación tiene un PDF con su protocolo (doc 05 §6).</summary>
public enum ProtocolDocumentRelation
{
    /// <summary>El PDF creó el protocolo.</summary>
    Created,

    /// <summary>Otra impresión con el mismo pedido: se registra y no se crea nada.</summary>
    SameContent,

    /// <summary>Otra impresión con un pedido distinto: se registra y va a revisión, sin cambiar el protocolo.</summary>
    ChangedContent,
}

/// <summary>Tipos de caso de revisión (doc 03 <c>caso_revision.tipo</c>). Los de resultados llegan en H8b y H8c.</summary>
public enum ReviewCaseType
{
    /// <summary>El PDF no pasó la validación (doc 05 §4).</summary>
    PdfRejected,

    /// <summary>Se reimprimió un protocolo con otro pedido (doc 05 §6).</summary>
    ProtocolReprintedWithChanges,

    /// <summary>El protocolo pide prácticas que no están en el catálogo (doc 05 §6).</summary>
    UnknownPractice,
}

/// <summary>
/// Un caso por abrir. Se refiere a un protocolo, a un PDF, o a los dos. No se abren dos casos abiertos iguales
/// (mismo tipo y mismas referencias): volver a procesar no los duplica.
/// </summary>
/// <param name="Reason">Por qué, en texto para el operador.</param>
public sealed record NewReviewCase(ReviewCaseType Type, string Reason, long? ProtocolId = null, long? PdfDocumentId = null);
