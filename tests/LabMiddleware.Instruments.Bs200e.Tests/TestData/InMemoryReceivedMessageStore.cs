using LabMiddleware.Application.Ingestion;

namespace LabMiddleware.Instruments.Bs200e.Tests.TestData;

/// <summary>
/// Almacén en memoria para probar la ingesta sin PostgreSQL. Igual que el real, no guarda dos veces
/// la misma posición del diario. El real se prueba en LabMiddleware.Persistence.Tests.
/// </summary>
internal sealed class InMemoryReceivedMessageStore : IReceivedMessageStore
{
    public List<ReceivedMessage> Messages { get; } = [];

    public List<ConnectionEvent> OpenedConnections { get; } = [];

    public List<ConnectionEvent> ClosedConnections { get; } = [];

    /// <summary>Cuántas veces se pidió guardar un mensaje, incluidos los que ya estaban.</summary>
    public int SaveMessageCallCount { get; private set; }

    public Task<bool> SaveMessageAsync(ReceivedMessage message, CancellationToken cancellationToken)
    {
        SaveMessageCallCount++;

        foreach (ReceivedMessage saved in Messages)
        {
            if (saved.JournalFile == message.JournalFile && saved.JournalOffset == message.JournalOffset)
            {
                return Task.FromResult(false);
            }
        }

        Messages.Add(message);
        return Task.FromResult(true);
    }

    public Task SaveConnectionOpenedAsync(ConnectionEvent opened, CancellationToken cancellationToken)
    {
        OpenedConnections.Add(opened);
        return Task.CompletedTask;
    }

    public Task SaveConnectionClosedAsync(ConnectionEvent closed, CancellationToken cancellationToken)
    {
        ClosedConnections.Add(closed);
        return Task.CompletedTask;
    }
}
