using LabMiddleware.Application.Orders;
using LabMiddleware.Domain.Catalog;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Domain.Samples;

namespace LabMiddleware.Application.Cross;

/// <summary>El catálogo de prácticas y el mapeo de pruebas, leídos juntos de la base.</summary>
public sealed record Catalogs(PracticeCatalog Practices, TestCatalog Tests);

/// <summary>Un PDF guardado que todavía no se convirtió en protocolo ni en caso.</summary>
/// <param name="Order">El pedido; null si el PDF se rechazó.</param>
public sealed record PdfToProcess(long PdfDocumentId, ReceivedPdfStatus Status, ProtocolOrder? Order, IReadOnlyList<string> RejectionReasons);

/// <summary>Un protocolo que ya existe, con el pedido del PDF que lo creó (para comparar reimpresiones).</summary>
/// <param name="SourceOrder">Null si el protocolo se creó a mano (H9b): no vino de un PDF.</param>
public sealed record ExistingProtocol(long Id, ProtocolOrder? SourceOrder);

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

/// <summary>
/// Un caso por abrir, con sus referencias (las que correspondan al tipo). No se abren dos casos abiertos iguales
/// (mismo tipo y mismas referencias): volver a procesar no los duplica.
/// </summary>
/// <param name="Reason">Por qué, en texto para el operador.</param>
/// <param name="Proposal">Lo que se le propone al operador; null si no hay nada que proponer.</param>
public sealed record NewReviewCase(
    ReviewCaseType Type,
    string Reason,
    long? ProtocolId = null,
    long? PdfDocumentId = null,
    long? ReceivedResultId = null,
    long? DeviceSampleId = null,
    long? RawMessageId = null,
    long? DeterminationId = null,
    CaseProposal? Proposal = null);

/// <summary>Un resultado recibido que todavía no se agrupó en una muestra.</summary>
public sealed record UngroupedResult(
    long ResultId,
    SampleKey Sample,
    IReadOnlyList<SampleIdentificationIssue> IdentificationIssues);

/// <summary>Configuración del cruce, sección <c>Cross</c> de appsettings.</summary>
public sealed class CrossOptions
{
    public const string SectionName = "Cross";

    /// <summary>
    /// Cuánto se espera el protocolo antes de pasar el resultado a "sin asignar" (doc 06 §3; decisión de MATI,
    /// 03/12: 2 h). Si el PDF llega después, el resultado se vuelve a cruzar igual.
    /// </summary>
    public int AwaitingProtocolTimeoutMinutes { get; set; } = 120;
}
