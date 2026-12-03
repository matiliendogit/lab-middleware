using LabMiddleware.Application.Orders;

namespace LabMiddleware.Orders.Pdf.Tests.TestData;

/// <summary>
/// Almacén en memoria para probar el sondeo sin PostgreSQL. Igual que el real, no guarda dos veces el mismo
/// SHA-256. Con <see cref="IsDown"/> simula una base caída. El real se prueba en LabMiddleware.Persistence.Tests.
/// </summary>
internal sealed class InMemoryPdfStore : IReceivedPdfStore
{
    public List<ReceivedPdf> Saved { get; } = [];

    public bool IsDown { get; set; }

    /// <summary>Cuántas veces se preguntó por un hash: sirve para saber si el sondeo volvió a leer un archivo.</summary>
    public int ExistsCallCount { get; private set; }

    public Task<bool> ExistsAsync(byte[] sha256, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        ExistsCallCount++;
        return Task.FromResult(Contains(sha256));
    }

    public Task<bool> SaveAsync(ReceivedPdf pdf, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        if (Contains(pdf.Sha256))
        {
            return Task.FromResult(false);
        }

        Saved.Add(pdf);
        return Task.FromResult(true);
    }

    private bool Contains(byte[] sha256)
    {
        foreach (ReceivedPdf saved in Saved)
        {
            if (saved.Sha256.AsSpan().SequenceEqual(sha256))
            {
                return true;
            }
        }

        return false;
    }

    private void ThrowIfDown()
    {
        if (IsDown)
        {
            throw new InvalidOperationException("Base caída (simulada).");
        }
    }
}
