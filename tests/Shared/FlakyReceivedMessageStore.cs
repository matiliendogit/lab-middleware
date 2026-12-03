using LabMiddleware.Application.Ingestion;

namespace LabMiddleware.TestSupport;

/// <summary>
/// Envuelve un almacén y lo hace fallar a pedido, para probar la durabilidad (doc 08 §2.2):
/// "base caída" mientras <see cref="IsDown"/> es true, o un corte después de cierta cantidad de mensajes guardados.
/// </summary>
internal sealed class FlakyReceivedMessageStore(IReceivedMessageStore inner) : IReceivedMessageStore
{
    private int _savedMessageCount;

    public bool IsDown { get; set; }

    /// <summary>Cuántas llamadas se rechazaron por "base caída": sirve para saber que la ingesta ya lo intentó.</summary>
    public int RejectedCallCount { get; private set; }

    /// <summary>Después de guardar esta cantidad de mensajes, falla como si el proceso se cortara. Null: nunca.</summary>
    public int? FailAfterSavedMessages { get; set; }

    public async Task<bool> SaveMessageAsync(ReceivedMessage message, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        if (FailAfterSavedMessages is not null && _savedMessageCount >= FailAfterSavedMessages)
        {
            throw new InvalidOperationException("Corte simulado a mitad de la ingesta.");
        }

        bool isNew = await inner.SaveMessageAsync(message, cancellationToken);
        if (isNew)
        {
            _savedMessageCount++;
        }

        return isNew;
    }

    public Task SaveConnectionOpenedAsync(ConnectionEvent opened, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        return inner.SaveConnectionOpenedAsync(opened, cancellationToken);
    }

    public Task SaveConnectionClosedAsync(ConnectionEvent closed, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        return inner.SaveConnectionClosedAsync(closed, cancellationToken);
    }

    private void ThrowIfDown()
    {
        if (IsDown)
        {
            RejectedCallCount++;
            throw new InvalidOperationException("Base caída (simulada).");
        }
    }
}
