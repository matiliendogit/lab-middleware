using LabMiddleware.Application.Results;
using LabMiddleware.Domain.Editing;
using LabMiddleware.Persistence;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Host.Api;

/// <summary>
/// Un resultado como lo ve el operador (doc 07 §2.2). Los valores van como texto ya formateado, con coma (D21, K28):
/// el front no convierte ni calcula.
/// </summary>
/// <param name="Value">El que va a la hoja: con factor, corregido o el del equipo, con los decimales del mapeo.</param>
/// <param name="OriginalValue">El que mandó el equipo, con el mismo formato (R33: el original a un clic).</param>
/// <param name="TransmittedValue">OBX-5 tal cual llegó.</param>
/// <param name="HasMark">La marca única de la hoja (D9).</param>
/// <param name="ValueVersion">La versión del valor que hay que mandar al editarlo (escenario 11).</param>
/// <param name="AssignmentId">La asignación vigente que hay que mandar al desasignar o reasignar.</param>
/// <param name="IsChosen">Si el operador lo eligió entre varios resultados de su determinación (R18).</param>
public sealed record ResultDto(
    long Id,
    string TestCode,
    string TestName,
    string? Variant,
    string Unit,
    string Value,
    string OriginalValue,
    string TransmittedValue,
    bool HasMark,
    bool IsDoubtful,
    string? DilutionFactor,
    int ValueVersion,
    string Identification,
    string SampleNumber,
    string SampleTime,
    string SampleType,
    bool IsUrgent,
    DateTimeOffset ReceivedAt,
    string? DilutionText,
    int? ProposedDilutionFactor,
    AutomaticDilution AutomaticDilution,
    long? AssignmentId,
    string? AssignedProtocolNumber,
    bool IsChosen);

/// <summary>Lee resultados con su valor vigente, su formato y su asignación. Lo usan todas las pantallas.</summary>
internal static class ResultReader
{
    public static async Task<List<ResultDto>> ReadAsync(LabDbContext db, IReadOnlyCollection<long> resultIds, CancellationToken cancellationToken)
    {
        var rows = await (
            from result in db.ReceivedResults
            join message in db.RawMessages on result.RawMessageId equals message.Id
            where resultIds.Contains(result.Id)
            orderby result.Id
            select new { Result = result, message.ReceivedAt })
            .ToListAsync(cancellationToken);

        // shortcut: un solo equipo (doc 02 §7), así que el código de prueba alcanza como clave; con otro, sumar el equipo.
        Dictionary<string, TestMapping> mappings = await db.TestMappings.AsNoTracking().ToDictionaryAsync(m => m.TestCode, cancellationToken);

        List<ResultValueVersion> versions = await db.ResultValueVersions
            .Where(v => resultIds.Contains(v.ReceivedResultId))
            .OrderBy(v => v.VersionNumber)
            .ToListAsync(cancellationToken);

        var assignments = await (
            from assignment in db.ResultAssignments
            join determination in db.ProtocolDeterminations on assignment.ProtocolDeterminationId equals determination.Id
            join protocol in db.Protocols on determination.ProtocolId equals protocol.Id
            where assignment.IsCurrent && resultIds.Contains(assignment.ReceivedResultId)
            select new { assignment.Id, assignment.ReceivedResultId, DeterminationId = determination.Id, determination.ChosenResultId, protocol.Number })
            .ToListAsync(cancellationToken);

        List<long> determinationIds = assignments.Select(a => a.DeterminationId).Distinct().ToList();
        Dictionary<long, int> resultsPerDetermination = await db.ResultAssignments
            .Where(a => a.IsCurrent && determinationIds.Contains(a.ProtocolDeterminationId))
            .GroupBy(a => a.ProtocolDeterminationId)
            .ToDictionaryAsync(group => group.Key, group => group.Count(), cancellationToken);

        var dtos = new List<ResultDto>();
        foreach (var row in rows)
        {
            ReceivedResult result = row.Result;
            ResultValueVersion? latest = versions.LastOrDefault(v => v.ReceivedResultId == result.Id);
            ResultValueState state = latest is null
                ? ResultValueState.Original
                : new ResultValueState(latest.DilutionFactor, latest.ManualValueText, latest.ManualValue, latest.IsDoubtful);

            var assignment = assignments.SingleOrDefault(a => a.ReceivedResultId == result.Id);
            bool isChosen = assignment is not null
                && assignment.ChosenResultId == result.Id
                && resultsPerDetermination.GetValueOrDefault(assignment.DeterminationId) > 1;

            TestMapping? mapping = mappings.GetValueOrDefault(result.TestCode);
            int? decimals = mapping?.Decimals;
            DisplayedValue shown = DisplayedValue.From(result.ValueDecimal, result.ValueText, state, isChosen);
            DisplayedValue original = DisplayedValue.From(result.ValueDecimal, result.ValueText, ResultValueState.Original, isChosenAmongSeveral: false);

            dtos.Add(new ResultDto(
                result.Id,
                result.TestCode,
                result.TestName,
                mapping?.Variant,
                result.Unit,
                ValueFormatter.Format(shown, decimals),
                ValueFormatter.Format(original, decimals),
                result.ValueText,
                shown.HasMark,
                state.IsDoubtful,
                state.DilutionFactor is null ? null : ValueFormatter.Format(state.DilutionFactor.Value, decimals: null),
                latest?.VersionNumber ?? 0,
                result.SampleIdentificationText,
                result.SampleNumber,
                result.SampleTimeText,
                result.SampleType,
                result.IsUrgent,
                row.ReceivedAt,
                result.DilutionText,
                result.ProposedDilutionFactor,
                result.AutomaticDilution,
                assignment?.Id,
                assignment?.Number,
                isChosen));
        }

        return dtos;
    }
}
