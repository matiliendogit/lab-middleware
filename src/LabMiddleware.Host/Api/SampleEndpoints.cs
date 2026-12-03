using LabMiddleware.Application.Editing;
using LabMiddleware.Persistence;
using LabMiddleware.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Host.Api;

/// <summary>Una muestra tal como la ve el equipo (doc 07 §2.4), para comparar con su pantalla.</summary>
public sealed record SampleDto(
    long Id,
    string SampleNumber,
    string SampleTime,
    string Identification,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ResultDto> Results);

public sealed record AssignSampleRequest(string ProtocolNumber);

/// <summary>Qué pasó con cada resultado al asignar la muestra.</summary>
public sealed record AssignSampleResponse(IReadOnlyList<string> Warnings, IReadOnlyList<SampleAssignmentLine> Lines);

/// <summary>Controles de calidad: solo lectura, nunca se asignan a un protocolo (R15, doc 07 §2.5).</summary>
public sealed record ControlDto(
    long Id,
    string TestCode,
    string TestName,
    string ControlName,
    string Lot,
    string Expiration,
    string Level,
    string Mean,
    string StandardDeviation,
    string Result,
    string Unit,
    string ControlTime,
    DateTimeOffset ReceivedAt);

internal static class SampleEndpoints
{
    public static void MapSampleEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/samples", ListSamplesAsync);
        api.MapPost("/samples/{id:long}/assign", AssignSampleAsync);
        api.MapGet("/controls", ListControlsAsync);
    }

    /// <summary>R29: en orden de llegada, por reloj del host.</summary>
    private static async Task<List<SampleDto>> ListSamplesAsync(IDbContextFactory<LabDbContext> contextFactory, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        List<DeviceSample> samples = await db.DeviceSamples.AsNoTracking().OrderBy(s => s.Id).ToListAsync(cancellationToken);
        var links = await db.SampleResults.Select(link => new { link.DeviceSampleId, link.ReceivedResultId }).ToListAsync(cancellationToken);
        List<ResultDto> results = await ResultReader.ReadAsync(db, links.Select(link => link.ReceivedResultId).ToList(), cancellationToken);

        var dtos = new List<SampleDto>();
        foreach (DeviceSample sample in samples)
        {
            List<long> resultIds = links.Where(link => link.DeviceSampleId == sample.Id).Select(link => link.ReceivedResultId).ToList();
            dtos.Add(new SampleDto(
                sample.Id,
                sample.SampleNumber,
                sample.SampleTimeText,
                sample.IdentificationText,
                sample.CreatedAt,
                results.Where(r => resultIds.Contains(r.Id)).ToList()));
        }

        return dtos;
    }

    private static async Task<Results<Ok<AssignSampleResponse>, ProblemHttpResult>> AssignSampleAsync(
        long id, AssignSampleRequest request, AssignmentActions actions, HttpContext context, CancellationToken cancellationToken)
    {
        SampleAssignmentOutcome outcome = await actions.AssignSampleAsync(id, request.ProtocolNumber, ApiResponses.Who(context), cancellationToken);
        if (outcome.Outcome.Status != EditStatus.Applied)
        {
            return ApiResponses.ProblemFor(outcome.Outcome);
        }

        return TypedResults.Ok(new AssignSampleResponse(outcome.Outcome.Warnings, outcome.Lines));
    }

    private static async Task<List<ControlDto>> ListControlsAsync(IDbContextFactory<LabDbContext> contextFactory, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var rows = await (
            from control in db.ReceivedQualityControls
            join message in db.RawMessages on control.RawMessageId equals message.Id
            orderby control.Id descending
            select new { Control = control, message.ReceivedAt })
            .ToListAsync(cancellationToken);

        var dtos = new List<ControlDto>();
        foreach (var row in rows)
        {
            ReceivedQualityControl control = row.Control;
            dtos.Add(new ControlDto(
                control.Id,
                control.TestCode,
                control.TestName,
                control.ControlName,
                control.Lot,
                control.ExpirationText,
                control.Level,
                ControlValue(control.Mean, control.MeanText),
                ControlValue(control.StandardDeviation, control.StandardDeviationText),
                ControlValue(control.Result, control.ResultText),
                control.Unit,
                control.ControlTimeText,
                row.ReceivedAt));
        }

        return dtos;
    }

    /// <summary>Con coma y sin ceros de más (D21); si no es un número, el texto tal como llegó.</summary>
    private static string ControlValue(decimal? number, string text)
    {
        return number is null ? text : Domain.Editing.ValueFormatter.Format(number.Value, decimals: null);
    }
}
