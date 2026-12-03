using System.Net;
using LabMiddleware.Application.Ingestion;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>
/// Guarda lo recibido en PostgreSQL. Cada operación abre su propio contexto y se puede repetir sin efecto,
/// porque al arrancar se vuelve a recorrer el diario (doc 02 §4).
/// </summary>
public sealed class ReceivedMessageStore(IDbContextFactory<LabDbContext> contextFactory) : IReceivedMessageStore
{
    public const string NoCloseRecordedReason = "sin cierre registrado";

    public async Task<bool> SaveMessageAsync(ReceivedMessage message, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        int deviceId = await GetDeviceIdAsync(db, message.DeviceName, cancellationToken);

        bool alreadySaved = await db.RawMessages.AnyAsync(
            m => m.DeviceId == deviceId && m.JournalFile == message.JournalFile && m.JournalOffset == message.JournalOffset,
            cancellationToken);
        if (alreadySaved)
        {
            return false;
        }

        // La apertura de la conexión llega antes en el diario; si no está (por ejemplo, porque su archivo ya se purgó),
        // se crea con la hora del mensaje, para no perder el mensaje por eso.
        await AddConnectionIfMissingAsync(db, deviceId, message, cancellationToken);
        db.RawMessages.Add(RawMessageMapper.ToEntity(message, deviceId));

        // Una sola transacción: el mensaje y sus resultados quedan juntos o no queda nada.
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task SaveConnectionOpenedAsync(ConnectionEvent opened, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        int deviceId = await GetDeviceIdAsync(db, opened.DeviceName, cancellationToken);
        DateTimeOffset openedAt = opened.At.ToUniversalTime();

        bool exists = await db.Connections.AnyAsync(c => c.Id == opened.ConnectionId, cancellationToken);
        if (!exists)
        {
            db.Connections.Add(NewConnection(opened.ConnectionId, deviceId, opened.RemoteAddress, opened.RemotePort, openedAt));
            await db.SaveChangesAsync(cancellationToken);
        }

        // El receptor atiende una conexión por vez (doc 04 §1): una anterior que siga abierta quedó así por un corte.
        // Solo las abiertas antes que esta, para que volver a recorrer el diario no cierre conexiones más nuevas.
        await db.Connections
            .Where(c => c.DeviceId == deviceId && c.ClosedAt == null && c.OpenedAt < openedAt)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(c => c.ClosedAt, openedAt)
                    .SetProperty(c => c.CloseReason, NoCloseRecordedReason),
                cancellationToken);
    }

    public async Task SaveConnectionClosedAsync(ConnectionEvent closed, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        int deviceId = await GetDeviceIdAsync(db, closed.DeviceName, cancellationToken);
        DateTimeOffset closedAt = closed.At.ToUniversalTime();

        // Pisa un "sin cierre registrado" puesto antes: el motivo real llegó después.
        int updated = await db.Connections
            .Where(c => c.Id == closed.ConnectionId)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(c => c.ClosedAt, closedAt)
                    .SetProperty(c => c.CloseReason, closed.CloseReason),
                cancellationToken);

        if (updated == 0)
        {
            // No estaba la apertura (por ejemplo, su archivo ya se purgó): se registra con lo que se sabe.
            DeviceConnection connection = NewConnection(closed.ConnectionId, deviceId, closed.RemoteAddress, closed.RemotePort, closedAt);
            connection.ClosedAt = closedAt;
            connection.CloseReason = closed.CloseReason;
            db.Connections.Add(connection);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task<int> GetDeviceIdAsync(LabDbContext db, string deviceName, CancellationToken cancellationToken)
    {
        Device? device = await db.Devices.SingleOrDefaultAsync(d => d.Name == deviceName, cancellationToken);
        if (device is null)
        {
            throw new InvalidOperationException($"El equipo '{deviceName}' no está en la tabla device.");
        }

        return device.Id;
    }

    private static async Task AddConnectionIfMissingAsync(
        LabDbContext db, int deviceId, ReceivedMessage message, CancellationToken cancellationToken)
    {
        bool exists = await db.Connections.AnyAsync(c => c.Id == message.ConnectionId, cancellationToken);
        if (exists)
        {
            return;
        }

        DateTimeOffset openedAt = message.ReceivedAt.ToUniversalTime();
        db.Connections.Add(NewConnection(message.ConnectionId, deviceId, message.RemoteAddress, message.RemotePort, openedAt));
    }

    private static DeviceConnection NewConnection(Guid id, int deviceId, string remoteAddress, int remotePort, DateTimeOffset openedAt)
    {
        return new DeviceConnection
        {
            Id = id,
            DeviceId = deviceId,
            RemoteAddress = IPAddress.Parse(remoteAddress),
            RemotePort = remotePort,
            OpenedAt = openedAt,
        };
    }
}
