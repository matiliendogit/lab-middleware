using LabMiddleware.Application.Cross;
using LabMiddleware.Application.Editing;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Persistence;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Host.Api;

/// <summary>
/// Un caso de la bandeja (doc 07 §2.3), con los resultados en juego y lo que se propone (D30: nunca se aplica solo).
/// </summary>
/// <param name="Version">La versión del caso que hay que mandar al decidir (escenario 11).</param>
/// <param name="ProtocolNumber">El protocolo del caso, si es de un protocolo o de una determinación.</param>
public sealed record CaseDto(
    long Id,
    uint Version,
    ReviewCaseType Type,
    ReviewTab Tab,
    string Reason,
    DateTimeOffset CreatedAt,
    string? ProtocolNumber,
    long? DeterminationId,
    long? SampleId,
    long? PdfDocumentId,
    CaseProposal? Proposal,
    IReadOnlyList<ResultDto> Results);

/// <param name="Factor">El factor a aplicar; null para el propuesto.</param>
public sealed record ConfirmDilutionRequest(uint ExpectedVersion, string? Factor, string? Note);

public sealed record AcceptRequest(uint ExpectedVersion, string? Note);

public sealed record DiscardRequest(uint ExpectedVersion, string Reason);

/// <summary>La bandeja: sin asignar, revisión y esperando protocolo (doc 07 §2.3), y las decisiones sobre los casos.</summary>
internal static class CaseEndpoints
{
    public static void MapCaseEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/cases", ListAsync);
        api.MapGet("/waiting-results", ListWaitingAsync);
        api.MapPost("/cases/{id:long}/confirm-dilution", ConfirmDilutionAsync);
        api.MapPost("/cases/{id:long}/accept", AcceptAsync);
        api.MapPost("/cases/{id:long}/discard", DiscardAsync);
    }

    private static async Task<List<CaseDto>> ListAsync(ReviewTab tab, IDbContextFactory<LabDbContext> contextFactory, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        List<ReviewCase> openCases = await db.ReviewCases.AsNoTracking()
            .Where(c => c.Status == ReviewCaseStatus.Open)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);

        var dtos = new List<CaseDto>();
        foreach (ReviewCase reviewCase in openCases)
        {
            ReviewCaseType type = Enum.Parse<ReviewCaseType>(reviewCase.Type);
            if (ReviewTabs.Of(type) != tab)
            {
                continue;
            }

            List<long> resultIds = await ResultIdsOfAsync(db, reviewCase, cancellationToken);
            dtos.Add(new CaseDto(
                reviewCase.Id,
                reviewCase.Version,
                type,
                tab,
                reviewCase.Reason,
                reviewCase.CreatedAt,
                await ProtocolNumberOfAsync(db, reviewCase, cancellationToken),
                reviewCase.ProtocolDeterminationId,
                reviewCase.DeviceSampleId,
                reviewCase.PdfDocumentId,
                CaseProposalJson.Read(reviewCase.ProposalJson),
                await ResultReader.ReadAsync(db, resultIds, cancellationToken)));
        }

        return dtos;
    }

    /// <summary>Esperando protocolo: no es un problema todavía (doc 06 §3); se muestra aparte.</summary>
    private static async Task<List<ResultDto>> ListWaitingAsync(
        ICrossStore crossStore, IDbContextFactory<LabDbContext> contextFactory, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResultToCross> waiting = await crossStore.GetPendingResultsAsync(cancellationToken);
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await ResultReader.ReadAsync(db, waiting.Select(r => r.ResultId).ToList(), cancellationToken);
    }

    private static async Task<ApiActionResult> ConfirmDilutionAsync(
        long id, ConfirmDilutionRequest request, ReviewActions reviews, HttpContext context, CancellationToken cancellationToken)
    {
        if (!ApiResponses.TryReadNumber(request.Factor, out decimal? factor))
        {
            return ApiResponses.NotANumber("El factor");
        }

        EditOutcome outcome = await reviews.ConfirmDilutionAsync(id, request.ExpectedVersion, factor, request.Note, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static async Task<ApiActionResult> AcceptAsync(
        long id, AcceptRequest request, ReviewActions reviews, HttpContext context, CancellationToken cancellationToken)
    {
        EditOutcome outcome = await reviews.AcceptWarningAsync(id, request.ExpectedVersion, request.Note, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static async Task<ApiActionResult> DiscardAsync(
        long id, DiscardRequest request, AssignmentActions actions, HttpContext context, CancellationToken cancellationToken)
    {
        EditOutcome outcome = await actions.DiscardCaseAsync(id, request.ExpectedVersion, request.Reason, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    /// <summary>Los resultados en juego: el del caso, los de su muestra o los de su determinación.</summary>
    private static async Task<List<long>> ResultIdsOfAsync(LabDbContext db, ReviewCase reviewCase, CancellationToken cancellationToken)
    {
        if (reviewCase.ReceivedResultId is not null)
        {
            return [reviewCase.ReceivedResultId.Value];
        }

        if (reviewCase.DeviceSampleId is not null)
        {
            return await db.SampleResults
                .Where(link => link.DeviceSampleId == reviewCase.DeviceSampleId)
                .Select(link => link.ReceivedResultId)
                .ToListAsync(cancellationToken);
        }

        if (reviewCase.ProtocolDeterminationId is not null)
        {
            return await db.ResultAssignments
                .Where(a => a.IsCurrent && a.ProtocolDeterminationId == reviewCase.ProtocolDeterminationId)
                .Select(a => a.ReceivedResultId)
                .ToListAsync(cancellationToken);
        }

        return [];
    }

    private static async Task<string?> ProtocolNumberOfAsync(LabDbContext db, ReviewCase reviewCase, CancellationToken cancellationToken)
    {
        if (reviewCase.ProtocolId is not null)
        {
            return await db.Protocols.Where(p => p.Id == reviewCase.ProtocolId).Select(p => p.Number).SingleAsync(cancellationToken);
        }

        if (reviewCase.ProtocolDeterminationId is not null)
        {
            return await (
                from determination in db.ProtocolDeterminations
                join protocol in db.Protocols on determination.ProtocolId equals protocol.Id
                where determination.Id == reviewCase.ProtocolDeterminationId
                select protocol.Number)
                .SingleAsync(cancellationToken);
        }

        return null;
    }
}
