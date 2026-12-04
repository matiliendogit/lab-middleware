using LabMiddleware.Domain.Cross;
using LabMiddleware.Persistence;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Host.Api;

/// <summary>Lee un protocolo con sus determinaciones, resultados y casos abiertos. Lo usan el detalle y la hoja.</summary>
internal static class ProtocolReader
{
    /// <returns>Null si no existe un protocolo con ese número.</returns>
    public static async Task<ProtocolDetailDto?> ReadAsync(LabDbContext db, string number, CancellationToken cancellationToken)
    {
        Protocol? protocol = await db.Protocols.AsNoTracking()
            .Include(p => p.Determinations)
            .SingleOrDefaultAsync(p => p.Number == number, cancellationToken);
        if (protocol is null)
        {
            return null;
        }

        List<long> determinationIds = protocol.Determinations.Select(d => d.Id).ToList();
        var assignments = await db.ResultAssignments
            .Where(a => a.IsCurrent && determinationIds.Contains(a.ProtocolDeterminationId))
            .Select(a => new { a.ProtocolDeterminationId, a.ReceivedResultId })
            .ToListAsync(cancellationToken);
        List<ResultDto> results = await ResultReader.ReadAsync(db, assignments.Select(a => a.ReceivedResultId).ToList(), cancellationToken);

        List<ReviewCase> openCases = await db.ReviewCases.AsNoTracking()
            .Where(c => c.Status == ReviewCaseStatus.Open && c.ProtocolDeterminationId != null && determinationIds.Contains(c.ProtocolDeterminationId.Value))
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);

        var determinations = new List<DeterminationDto>();
        foreach (ProtocolDetermination determination in protocol.Determinations.OrderBy(d => d.ItemOrder))
        {
            List<long> resultIds = assignments.Where(a => a.ProtocolDeterminationId == determination.Id).Select(a => a.ReceivedResultId).ToList();
            List<OpenCaseDto> cases = openCases
                .Where(c => c.ProtocolDeterminationId == determination.Id)
                .Select(c => new OpenCaseDto(c.Id, c.Version, Enum.Parse<ReviewCaseType>(c.Type), c.Reason))
                .ToList();

            determinations.Add(new DeterminationDto(
                determination.Id,
                determination.Version,
                determination.PracticeCode,
                determination.PracticeName,
                determination.PanelItem,
                determination.State,
                results.Where(r => resultIds.Contains(r.Id)).ToList(),
                cases));
        }

        return new ProtocolDetailDto(
            protocol.Id,
            protocol.Version,
            protocol.Number,
            protocol.OriginalNumber,
            protocol.Origin,
            protocol.Date,
            protocol.TimeText,
            ProtocolOrderJson.DeserializePatient(protocol.PatientJson),
            protocol.FreeTextLines,
            determinations);
    }
}
