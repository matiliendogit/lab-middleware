using LabMiddleware.Application.Editing;
using LabMiddleware.Application.Orders;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Persistence;
using LabMiddleware.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Host.Api;

/// <summary>Una fila de la lista de protocolos (doc 07 §2.2). Avance = recibidas sobre pedidas a este equipo.</summary>
public sealed record ProtocolSummaryDto(
    long Id,
    string Number,
    string OriginalNumber,
    string PatientName,
    DateOnly Date,
    ProtocolOrigin Origin,
    bool IsUrgent,
    int Received,
    int Requested,
    ProtocolStatus Status);

/// <summary>Un caso abierto sobre una determinación, para decidir desde el detalle (aceptar el aviso, elegir).</summary>
public sealed record OpenCaseDto(long Id, uint Version, ReviewCaseType Type, string Reason);

/// <param name="Version">La versión de la determinación que hay que mandar al elegir un resultado (escenario 11).</param>
public sealed record DeterminationDto(
    long Id,
    uint Version,
    string PracticeCode,
    string PracticeName,
    string? PanelItem,
    DeterminationState State,
    IReadOnlyList<ResultDto> Results,
    IReadOnlyList<OpenCaseDto> OpenCases);

/// <param name="Version">La versión del protocolo que hay que mandar al editarlo.</param>
public sealed record ProtocolDetailDto(
    long Id,
    uint Version,
    string Number,
    string OriginalNumber,
    ProtocolOrigin Origin,
    DateOnly Date,
    string TimeText,
    OrderPatient Patient,
    IReadOnlyList<string> FreeTextLines,
    IReadOnlyList<DeterminationDto> Determinations);

public sealed record PracticeRequest(string Code, string Name);

public sealed record CreateProtocolRequest(string Number, DateOnly Date, OrderPatient Patient, IReadOnlyList<PracticeRequest> Practices);

/// <param name="Number">Null si no cambia.</param>
/// <param name="Patient">Null si no cambia.</param>
public sealed record EditProtocolRequest(uint ExpectedVersion, string? Number, OrderPatient? Patient);

/// <summary>Filtros de la lista de protocolos (doc 07 §2.2).</summary>
public enum ProtocolFilter
{
    All,
    Pending,
    Complete,
    InReview,
}

internal static class ProtocolEndpoints
{
    public static void MapProtocolEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/protocols", ListAsync);
        api.MapGet("/protocols/{number}", GetDetailAsync);
        api.MapPost("/protocols", CreateAsync);
        api.MapPut("/protocols/{id:long}", EditAsync);
    }

    /// <param name="search">Parte del número de protocolo.</param>
    private static async Task<List<ProtocolSummaryDto>> ListAsync(
        IDbContextFactory<LabDbContext> contextFactory, CancellationToken cancellationToken, ProtocolFilter filter = ProtocolFilter.All, string? search = null)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        IQueryable<Protocol> query = db.Protocols.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(p => p.Number.Contains(search.Trim()));
        }

        List<Protocol> protocols = await query.OrderByDescending(p => p.Id).ToListAsync(cancellationToken);
        List<long> protocolIds = protocols.Select(p => p.Id).ToList();

        var states = await db.ProtocolDeterminations
            .Where(d => protocolIds.Contains(d.ProtocolId))
            .Select(d => new { d.ProtocolId, d.State })
            .ToListAsync(cancellationToken);

        // R31: urgente si alguna muestra asignada al protocolo vino con OBR-5 = Y.
        List<long> urgentProtocolIds = await (
            from assignment in db.ResultAssignments
            join determination in db.ProtocolDeterminations on assignment.ProtocolDeterminationId equals determination.Id
            join result in db.ReceivedResults on assignment.ReceivedResultId equals result.Id
            where assignment.IsCurrent && result.IsUrgent && protocolIds.Contains(determination.ProtocolId)
            select determination.ProtocolId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var summaries = new List<ProtocolSummaryDto>();
        foreach (Protocol protocol in protocols)
        {
            ProtocolProgress progress = ProtocolProgress.Of(states.Where(s => s.ProtocolId == protocol.Id).Select(s => s.State));
            if (!Matches(filter, progress.Status))
            {
                continue;
            }

            summaries.Add(new ProtocolSummaryDto(
                protocol.Id,
                protocol.Number,
                protocol.OriginalNumber,
                ProtocolOrderJson.DeserializePatient(protocol.PatientJson).Name,
                protocol.Date,
                protocol.Origin,
                urgentProtocolIds.Contains(protocol.Id),
                progress.Received,
                progress.Requested,
                progress.Status));
        }

        return summaries;
    }

    private static async Task<Results<Ok<ProtocolDetailDto>, NotFound>> GetDetailAsync(string number, IDbContextFactory<LabDbContext> contextFactory, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        Protocol? protocol = await db.Protocols.AsNoTracking()
            .Include(p => p.Determinations)
            .SingleOrDefaultAsync(p => p.Number == number, cancellationToken);
        if (protocol is null)
        {
            return TypedResults.NotFound();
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

        return TypedResults.Ok(new ProtocolDetailDto(
            protocol.Id,
            protocol.Version,
            protocol.Number,
            protocol.OriginalNumber,
            protocol.Origin,
            protocol.Date,
            protocol.TimeText,
            ProtocolOrderJson.DeserializePatient(protocol.PatientJson),
            protocol.FreeTextLines,
            determinations));
    }

    private static async Task<ApiActionResult> CreateAsync(
        CreateProtocolRequest request, ProtocolActions actions, HttpContext context, CancellationToken cancellationToken)
    {
        List<RequestedPractice> practices = request.Practices.Select(p => new RequestedPractice(p.Code, p.Name)).ToList();
        var manual = new ManualProtocolRequest(request.Number, request.Date, request.Patient, practices);
        EditOutcome outcome = await actions.CreateManualAsync(manual, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static async Task<ApiActionResult> EditAsync(
        long id, EditProtocolRequest request, ProtocolActions actions, HttpContext context, CancellationToken cancellationToken)
    {
        EditOutcome outcome = await actions.EditAsync(id, request.ExpectedVersion, request.Number, request.Patient, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }

    private static bool Matches(ProtocolFilter filter, ProtocolStatus status)
    {
        switch (filter)
        {
            case ProtocolFilter.Pending:
                return status != ProtocolStatus.Complete;
            case ProtocolFilter.Complete:
                return status == ProtocolStatus.Complete;
            case ProtocolFilter.InReview:
                return status == ProtocolStatus.InReview;
            default:
                return true;
        }
    }
}
