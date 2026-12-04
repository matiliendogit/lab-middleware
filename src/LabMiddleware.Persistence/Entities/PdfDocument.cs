using LabMiddleware.Application.Orders;

namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Un PDF de protocolo leído de la carpeta compartida (doc 03 <c>documento_pdf</c>). Capa inmutable: el rol de
/// aplicación solo lo inserta. La copia del archivo está en la carpeta local de copias (decisión de MATI, 03/12).
/// </summary>
public sealed class PdfDocument
{
    public long Id { get; set; }

    public required string FileName { get; set; }

    public required string OriginalPath { get; set; }

    /// <summary>Idempotencia (D17): no se repite.</summary>
    public required byte[] Sha256 { get; set; }

    public long SizeBytes { get; set; }

    public DateTimeOffset ModifiedAt { get; set; }

    public DateTimeOffset DetectedAt { get; set; }

    /// <summary>Relativa a la carpeta de copias: <c>AAAA-MM-DD/hash.pdf</c> (D29).</summary>
    public required string CopyPath { get; set; }

    public ReceivedPdfStatus Status { get; set; }

    public required string[] RejectionReasons { get; set; }

    public string? RejectionDetail { get; set; }

    public required string[] Warnings { get; set; }

    /// <summary>Número de protocolo leído, para que el cruce (H8) lo busque; null si se rechazó.</summary>
    public string? ProtocolNumber { get; set; }

    /// <summary>El pedido leído, como JSON (<c>jsonb</c>); null si se rechazó. Nunca lleva DNI ni saldo.</summary>
    public string? OrderJson { get; set; }
}
