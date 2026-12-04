using LabMiddleware.Application.Editing;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Persistence;
using LabMiddleware.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LabMiddleware.Host.Api;

/// <summary>La última impresión de un protocolo.</summary>
public sealed record PrintDto(int Version, DateTimeOffset PrintedAt);

/// <summary>
/// La hoja por protocolo (doc 07 §3), ya armada por el backend: el front solo la muestra e imprime (regla 13).
/// </summary>
/// <param name="Version">La versión impresa; null en la vista previa.</param>
/// <param name="ChangedSincePrint">Si el contenido cambió desde la última impresión (doc 07 §3.2).</param>
public sealed record SheetDto(
    SheetHeader Header,
    IReadOnlyList<SheetLine> Lines,
    int PendingCount,
    bool IsPartial,
    int? Version,
    DateTimeOffset GeneratedAt,
    PrintDto? LastPrint,
    bool ChangedSincePrint);

internal static class SheetEndpoints
{
    public static void MapSheetEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/protocols/{number}/sheet", GetSheetAsync);
        api.MapPost("/protocols/{number}/prints", PrintAsync);
    }

    /// <summary>Arma la hoja desde lo que ve el operador en el detalle.</summary>
    public static ProtocolSheet BuildSheet(ProtocolDetailDto protocol)
    {
        var header = new SheetHeader(
            protocol.Number,
            protocol.Date,
            protocol.Patient.Name,
            protocol.Patient.AgeText,
            protocol.Patient.Physician,
            protocol.Patient.HealthInsurance,
            protocol.FreeTextLines);

        var determinations = new List<SheetDetermination>();
        foreach (DeterminationDto determination in protocol.Determinations)
        {
            List<SheetResult> results = determination.Results
                .Select(r => new SheetResult(r.Value, r.Unit, r.HasMark, r.IsDoubtful, r.IsChosen))
                .ToList();
            determinations.Add(new SheetDetermination(
                determination.PracticeCode, determination.PracticeName, determination.PanelItem, determination.State, results));
        }

        return ProtocolSheetBuilder.Build(header, determinations);
    }

    public static async Task<ProtocolPrint?> LastPrintAsync(LabDbContext db, long protocolId, CancellationToken cancellationToken)
    {
        return await db.ProtocolPrints.AsNoTracking()
            .Where(p => p.ProtocolId == protocolId)
            .OrderByDescending(p => p.Version)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static async Task<Results<Ok<SheetDto>, NotFound>> GetSheetAsync(
        string number, IDbContextFactory<LabDbContext> contextFactory, TimeProvider clock, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        ProtocolDetailDto? protocol = await ProtocolReader.ReadAsync(db, number, cancellationToken);
        if (protocol is null)
        {
            return TypedResults.NotFound();
        }

        ProtocolSheet sheet = BuildSheet(protocol);
        ProtocolPrint? lastPrint = await LastPrintAsync(db, protocol.Id, cancellationToken);
        return TypedResults.Ok(ToDto(sheet, version: null, clock.GetUtcNow(), lastPrint));
    }

    /// <summary>Registra la impresión y devuelve la hoja con su versión, para imprimirla tal cual (doc 07 §3.2).</summary>
    private static async Task<Results<Ok<SheetDto>, NotFound, ProblemHttpResult>> PrintAsync(
        string number, IDbContextFactory<LabDbContext> contextFactory, TimeProvider clock, HttpContext context, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        ProtocolDetailDto? protocol = await ProtocolReader.ReadAsync(db, number, cancellationToken);
        if (protocol is null)
        {
            return TypedResults.NotFound();
        }

        ProtocolSheet sheet = BuildSheet(protocol);
        ProtocolPrint? lastPrint = await LastPrintAsync(db, protocol.Id, cancellationToken);
        var print = new ProtocolPrint
        {
            ProtocolId = protocol.Id,
            Version = (lastPrint?.Version ?? 0) + 1,
            Fingerprint = sheet.Fingerprint,
            PrintedAt = clock.GetUtcNow(),
            Workstation = ApiResponses.Who(context).Workstation,
        };
        db.ProtocolPrints.Add(print);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Dos puestos imprimieron a la vez: la base rechazó la segunda con la misma versión.
            return ApiResponses.ProblemFor(EditOutcome.Conflict("Otro puesto imprimió esta hoja al mismo tiempo. Volvé a imprimir."));
        }

        return TypedResults.Ok(ToDto(sheet, print.Version, print.PrintedAt, print));
    }

    private static SheetDto ToDto(ProtocolSheet sheet, int? version, DateTimeOffset generatedAt, ProtocolPrint? lastPrint)
    {
        PrintDto? last = lastPrint is null ? null : new PrintDto(lastPrint.Version, lastPrint.PrintedAt);
        bool changedSincePrint = lastPrint is not null && lastPrint.Fingerprint != sheet.Fingerprint;
        return new SheetDto(sheet.Header, sheet.Lines, sheet.PendingCount, sheet.IsPartial, version, generatedAt, last, changedSincePrint);
    }
}
