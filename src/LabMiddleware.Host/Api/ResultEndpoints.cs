using LabMiddleware.Application.Editing;
using LabMiddleware.Domain.Editing;
using LabMiddleware.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Host.Api;

/// <param name="Factor">"Multiplicar por", como lo tipeó el operador (doc 06 §6.1).</param>
public sealed record FactorRequest(IReadOnlyList<ValueEdit> Results, string Factor, string? Note);

public sealed record CorrectionRequest(int ExpectedVersion, string Value, string? Note);

public sealed record DoubtfulRequest(int ExpectedVersion, bool IsDoubtful, string? Note);

public sealed record RestoreRequest(int ExpectedVersion, string? Note);

/// <param name="ExpectedAssignmentId">La asignación vigente que vio el operador; null si lo vio sin asignar.</param>
public sealed record AssignRequest(long? ExpectedAssignmentId, string ProtocolNumber);

public sealed record UnassignRequest(long ExpectedAssignmentId, string? Reason);

/// <param name="Factor">El factor a confirmar si el elegido viene de una muestra con DIL; null para el propuesto.</param>
public sealed record ChooseRequest(uint ExpectedVersion, long ResultId, string? Factor, string? Note);

/// <summary>Una versión del valor, para el historial (doc 07 §2.2). El valor va formateado.</summary>
public sealed record HistoryEntryDto(
    int Number,
    EditReason Reason,
    string? Value,
    string? DilutionFactor,
    string? TypedValue,
    bool IsDoubtful,
    string? Note,
    DateTimeOffset CreatedAt);

/// <summary>Las acciones sobre un resultado (doc 07 §2.2) y la elección en un duplicado.</summary>
internal static class ResultEndpoints
{
    public static void MapResultEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapPost("/results/factor", ApplyFactorAsync);
        api.MapPost("/results/{id:long}/correction", CorrectAsync);
        api.MapPost("/results/{id:long}/doubtful", SetDoubtfulAsync);
        api.MapPost("/results/{id:long}/restore", RestoreAsync);
        api.MapPost("/results/{id:long}/assign", AssignAsync);
        api.MapPost("/results/{id:long}/unassign", UnassignAsync);
        api.MapGet("/results/{id:long}/history", GetHistoryAsync);
        api.MapPost("/determinations/{id:long}/choose", ChooseAsync);
    }

    private static async Task<ApiActionResult> ApplyFactorAsync(
        FactorRequest request, ResultValueEditor values, HttpContext context, CancellationToken cancellationToken)
    {
        if (!ApiResponses.TryReadNumber(request.Factor, out decimal? factor) || factor is null)
        {
            return ApiResponses.NotANumber("El factor");
        }

        EditOutcome outcome = await values.ApplyFactorAsync(request.Results, factor.Value, request.Note, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static async Task<ApiActionResult> CorrectAsync(
        long id, CorrectionRequest request, ResultValueEditor values, HttpContext context, CancellationToken cancellationToken)
    {
        var edit = new ValueEdit(id, request.ExpectedVersion);
        EditOutcome outcome = await values.CorrectValueAsync(edit, request.Value, request.Note, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static async Task<ApiActionResult> SetDoubtfulAsync(
        long id, DoubtfulRequest request, ResultValueEditor values, HttpContext context, CancellationToken cancellationToken)
    {
        var edit = new ValueEdit(id, request.ExpectedVersion);
        EditOutcome outcome = await values.SetDoubtfulAsync(edit, request.IsDoubtful, request.Note, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static async Task<ApiActionResult> RestoreAsync(
        long id, RestoreRequest request, ResultValueEditor values, HttpContext context, CancellationToken cancellationToken)
    {
        var edit = new ValueEdit(id, request.ExpectedVersion);
        EditOutcome outcome = await values.RestoreOriginalAsync(edit, request.Note, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static async Task<ApiActionResult> AssignAsync(
        long id, AssignRequest request, AssignmentActions actions, HttpContext context, CancellationToken cancellationToken)
    {
        EditOutcome outcome = await actions.AssignResultAsync(id, request.ExpectedAssignmentId, request.ProtocolNumber, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static async Task<ApiActionResult> UnassignAsync(
        long id, UnassignRequest request, AssignmentActions actions, HttpContext context, CancellationToken cancellationToken)
    {
        EditOutcome outcome = await actions.UnassignAsync(id, request.ExpectedAssignmentId, request.Reason, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static async Task<ApiActionResult> ChooseAsync(
        long id, ChooseRequest request, ReviewActions reviews, HttpContext context, CancellationToken cancellationToken)
    {
        if (!ApiResponses.TryReadNumber(request.Factor, out decimal? factor))
        {
            return ApiResponses.NotANumber("El factor");
        }

        EditOutcome outcome = await reviews.ChooseResultAsync(id, request.ExpectedVersion, request.ResultId, factor, request.Note, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static async Task<List<HistoryEntryDto>> GetHistoryAsync(
        long id, ResultValueEditor values, IDbContextFactory<LabDbContext> contextFactory, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        int? decimals = await db.ReceivedResults
            .Where(r => r.Id == id)
            .Join(db.TestMappings, r => r.TestCode, m => m.TestCode, (r, m) => m.Decimals)
            .FirstOrDefaultAsync(cancellationToken);

        IReadOnlyList<ValueVersionView> history = await values.GetHistoryAsync(id, cancellationToken);
        var entries = new List<HistoryEntryDto>();
        foreach (ValueVersionView version in history)
        {
            entries.Add(new HistoryEntryDto(
                version.Number,
                version.Reason,
                version.DisplayedValue is null ? null : ValueFormatter.Format(version.DisplayedValue.Value, decimals),
                version.State.DilutionFactor is null ? null : ValueFormatter.Format(version.State.DilutionFactor.Value, decimals: null),
                version.State.ManualValueText,
                version.State.IsDoubtful,
                version.Note,
                version.CreatedAt));
        }

        return entries;
    }
}
