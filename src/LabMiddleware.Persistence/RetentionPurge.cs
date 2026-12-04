using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <param name="Cutoff">Se borra lo cuya última actividad sea anterior (doc 03 §6, D20).</param>
/// <param name="PdfFolderCutoff">
/// El sondeo vuelve a tomar los PDF modificados después de esta hora (PdfFolder:MaxFileAgeHours): esos no se
/// borran, porque se volverían a cargar como nuevos.
/// </param>
/// <param name="JournalDeviceFolder">La carpeta del diario del equipo, con un archivo por día.</param>
/// <param name="PdfCopyFolder">La carpeta de copias locales de los PDF.</param>
public sealed record PurgeRequest(DateTimeOffset Cutoff, DateTimeOffset PdfFolderCutoff, string JournalDeviceFolder, string PdfCopyFolder);

/// <param name="DeletedRows">Filas borradas por tabla. Sin datos de pacientes: se puede registrar tal cual.</param>
/// <param name="OverdueCount">Resultados que superaron la retención pero no se borran porque están sin resolver.</param>
public sealed record PurgeReport(IReadOnlyDictionary<string, int> DeletedRows, int DeletedFiles, int OverdueCount);

/// <summary>
/// La purga de retención (H12). Corre con el rol <c>lab_purge</c>, el único que puede borrar lo recibido (doc 03 §1).
/// Nunca borra lo que esté sin asignar, en revisión abierta o esperando protocolo (D20); borra lo inmutable y su
/// interpretación juntos, para no dejar referencias rotas.
/// </summary>
public sealed class RetentionPurge(string purgeConnectionString)
{
    // La auditoría de la configuración no tiene datos de pacientes y es la historia del mapeo: no se purga.
    private const string MappingEntity = "TestMapping";

    public async Task<PurgeReport> PurgeAsync(PurgeRequest request, CancellationToken cancellationToken)
    {
        await using var db = new LabDbContext(LabDbContextOptions.Create(purgeConnectionString));

        PurgeSelection selection = await PurgeSelector.SelectAsync(db, request, cancellationToken);

        // Primero los archivos del diario: si después falla la base, los mensajes siguen ahí con sus bytes y se
        // borran en la próxima purga. Al revés, al reiniciar se volverían a cargar desde el diario (doc 02 §4).
        int deletedFiles = DeleteFiles(request.JournalDeviceFolder, selection.JournalFiles);

        Dictionary<string, int> deletedRows = await DeleteRowsAsync(db, selection, request.Cutoff, cancellationToken);

        deletedFiles += DeleteFiles(request.PdfCopyFolder, selection.PdfCopyPaths);
        return new PurgeReport(deletedRows, deletedFiles, selection.OverdueCount);
    }

    /// <summary>En orden de claves foráneas (ninguna borra en cascada, doc 03), todo en una transacción.</summary>
    private static async Task<Dictionary<string, int>> DeleteRowsAsync(
        LabDbContext db, PurgeSelection selection, DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        List<long> protocolIds = selection.ProtocolIds;
        List<long> determinationIds = selection.DeterminationIds;
        List<long> resultIds = selection.ResultIds;
        List<long> messageIds = selection.MessageIds;
        List<long> sampleIds = selection.SampleIds;
        List<long> pdfIds = selection.PdfIds;
        List<Guid> connectionIds = selection.ConnectionIds;

        var deleted = new Dictionary<string, int>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        deleted["review_case"] = await db.ReviewCases.Where(c => selection.CaseIds.Contains(c.Id)).ExecuteDeleteAsync(cancellationToken);
        deleted["protocol_print"] = await db.ProtocolPrints.Where(p => protocolIds.Contains(p.ProtocolId)).ExecuteDeleteAsync(cancellationToken);
        deleted["result_assignment"] = await db.ResultAssignments
            .Where(a => resultIds.Contains(a.ReceivedResultId) || determinationIds.Contains(a.ProtocolDeterminationId))
            .ExecuteDeleteAsync(cancellationToken);
        deleted["result_value_version"] = await db.ResultValueVersions.Where(v => resultIds.Contains(v.ReceivedResultId)).ExecuteDeleteAsync(cancellationToken);
        deleted["sample_result"] = await db.SampleResults.Where(l => resultIds.Contains(l.ReceivedResultId)).ExecuteDeleteAsync(cancellationToken);
        deleted["protocol_document"] = await db.ProtocolDocuments.Where(d => protocolIds.Contains(d.ProtocolId)).ExecuteDeleteAsync(cancellationToken);
        deleted["protocol_determination"] = await db.ProtocolDeterminations.Where(d => protocolIds.Contains(d.ProtocolId)).ExecuteDeleteAsync(cancellationToken);
        deleted["protocol"] = await db.Protocols.Where(p => protocolIds.Contains(p.Id)).ExecuteDeleteAsync(cancellationToken);
        deleted["device_sample"] = await db.DeviceSamples.Where(s => sampleIds.Contains(s.Id)).ExecuteDeleteAsync(cancellationToken);
        deleted["received_result"] = await db.ReceivedResults.Where(r => resultIds.Contains(r.Id)).ExecuteDeleteAsync(cancellationToken);
        deleted["received_quality_control"] = await db.ReceivedQualityControls.Where(c => messageIds.Contains(c.RawMessageId)).ExecuteDeleteAsync(cancellationToken);
        deleted["raw_message"] = await db.RawMessages.Where(m => messageIds.Contains(m.Id)).ExecuteDeleteAsync(cancellationToken);
        deleted["device_connection"] = await db.Connections.Where(c => connectionIds.Contains(c.Id)).ExecuteDeleteAsync(cancellationToken);
        deleted["pdf_document"] = await db.PdfDocuments.Where(d => pdfIds.Contains(d.Id)).ExecuteDeleteAsync(cancellationToken);
        deleted["audit_event"] = await db.AuditEvents
            .Where(e => e.OccurredAt < cutoff && e.EntityType != MappingEntity)
            .ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return deleted;
    }

    private static int DeleteFiles(string folder, IEnumerable<string> relativePaths)
    {
        int deleted = 0;
        foreach (string relativePath in relativePaths)
        {
            string path = Path.Combine(folder, relativePath);
            if (File.Exists(path))
            {
                File.Delete(path);
                deleted++;
            }
        }

        return deleted;
    }
}
