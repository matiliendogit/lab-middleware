using LabMiddleware.Application.Cross;

namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Qué PDF creó o repitió cada protocolo (doc 05 §6). Un PDF con fila acá ya está procesado.
/// </summary>
public sealed class ProtocolDocument
{
    /// <summary>Un PDF pertenece a un solo protocolo.</summary>
    public long PdfDocumentId { get; set; }

    public long ProtocolId { get; set; }

    public ProtocolDocumentRelation Relation { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
