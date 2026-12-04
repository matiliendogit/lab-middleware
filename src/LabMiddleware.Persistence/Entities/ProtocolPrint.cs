namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Una impresión de la hoja (doc 07 §3.2): cuándo y qué versión. El PDF no se guarda, se puede regenerar; el resumen
/// del contenido alcanza para saber si algo cambió después de imprimir.
/// </summary>
public sealed class ProtocolPrint
{
    public long Id { get; set; }

    public long ProtocolId { get; set; }

    /// <summary>1, 2, 3… por protocolo. Único con el protocolo: dos puestos no pueden imprimir la misma versión.</summary>
    public int Version { get; set; }

    /// <summary>El <c>Fingerprint</c> de la hoja impresa.</summary>
    public required string Fingerprint { get; set; }

    public DateTimeOffset PrintedAt { get; set; }

    /// <summary>La IP del puesto (D12: sin usuarios).</summary>
    public string? Workstation { get; set; }
}
