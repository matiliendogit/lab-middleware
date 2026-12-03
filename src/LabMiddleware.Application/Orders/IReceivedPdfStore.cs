namespace LabMiddleware.Application.Orders;

/// <summary>
/// Guarda los PDF leídos en la capa inmutable (doc 03 <c>documento_pdf</c>). Es el acceso a datos que necesita
/// el sondeo de la carpeta: la implementación real está en Persistence y las pruebas usan una en memoria.
/// </summary>
public interface IReceivedPdfStore
{
    /// <summary>Si ya hay un PDF guardado con ese SHA-256. Así no se vuelve a copiar ni a leer (D17).</summary>
    Task<bool> ExistsAsync(byte[] sha256, CancellationToken cancellationToken);

    /// <summary>Guarda el PDF. Devuelve false si ese SHA-256 ya estaba: en ese caso no hace nada.</summary>
    Task<bool> SaveAsync(ReceivedPdf pdf, CancellationToken cancellationToken);
}
