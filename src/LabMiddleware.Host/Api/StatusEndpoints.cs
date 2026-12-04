using LabMiddleware.Application.Cross;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Host.Retention;
using LabMiddleware.Orders.Pdf.Ingestion;
using LabMiddleware.Persistence;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Host.Api;

/// <summary>La barra de estado de todas las pantallas (doc 07 §2.1). "Sin mensajes" es un dato, no una alarma (R4).</summary>
/// <param name="DeviceConnectedSince">Desde cuándo está conectado el BS-200E; null si no lo está.</param>
/// <param name="DeviceDisconnectedSince">Desde cuándo está desconectado; null si nunca se conectó o si está conectado.</param>
/// <param name="PdfFolderAvailable">Null si todavía no hubo una vuelta del sondeo.</param>
/// <param name="OverdueCount">Resultados sin resolver que superaron la retención (doc 03 §6): no se purgan, se avisan.</param>
public sealed record StatusDto(
    DateTimeOffset? DeviceConnectedSince,
    DateTimeOffset? DeviceDisconnectedSince,
    DateTimeOffset? LastMessageAt,
    bool? PdfFolderAvailable,
    DateTimeOffset? PdfFolderPolledAt,
    int UnassignedCount,
    int ReviewCount,
    int WaitingCount,
    int OverdueCount);

internal static class StatusEndpoints
{
    public static void MapStatusEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/status", GetStatusAsync);
    }

    private static async Task<StatusDto> GetStatusAsync(
        IDbContextFactory<LabDbContext> contextFactory,
        ICrossStore crossStore,
        PdfFolderPoller pdfPoller,
        RetentionStatus retention,
        CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        DeviceConnection? lastConnection = await db.Connections.OrderByDescending(c => c.OpenedAt).FirstOrDefaultAsync(cancellationToken);
        DateTimeOffset? lastMessageAt = await db.RawMessages.MaxAsync(m => (DateTimeOffset?)m.ReceivedAt, cancellationToken);

        List<string> openCaseTypes = await db.ReviewCases
            .Where(c => c.Status == ReviewCaseStatus.Open)
            .Select(c => c.Type)
            .ToListAsync(cancellationToken);
        int unassigned = openCaseTypes.Count(type => ReviewTabs.Of(Enum.Parse<ReviewCaseType>(type)) == ReviewTab.Unassigned);

        // Esperando protocolo: los que el cruce todavía no pudo asignar ni mandar a un caso (doc 06 §3).
        IReadOnlyList<ResultToCross> waiting = await crossStore.GetPendingResultsAsync(cancellationToken);

        bool isConnected = lastConnection is not null && lastConnection.ClosedAt is null;
        PdfFolderStatus? folder = pdfPoller.LastStatus;
        return new StatusDto(
            isConnected ? lastConnection!.OpenedAt : null,
            isConnected ? null : lastConnection?.ClosedAt,
            lastMessageAt,
            folder?.IsAvailable,
            folder?.PolledAt,
            unassigned,
            openCaseTypes.Count - unassigned,
            waiting.Count,
            retention.OverdueCount);
    }
}
