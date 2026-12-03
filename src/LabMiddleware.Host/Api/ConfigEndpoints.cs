using LabMiddleware.Application.Cross;
using LabMiddleware.Application.Editing;
using LabMiddleware.Domain.Catalog;
using LabMiddleware.Instruments.Bs200e.Receiving;
using LabMiddleware.Orders.Pdf.Ingestion;
using LabMiddleware.Persistence;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Host.Api;

/// <summary>Una prueba del mapeo (R27). Solo se editan la variante activa (D22) y los decimales (R25).</summary>
public sealed record MappingDto(
    string TestCode,
    string TestName,
    string? Variant,
    TestKind Kind,
    string PracticeCode,
    string? PanelItem,
    bool IsVerified,
    bool IsActive,
    int? Decimals);

/// <summary>Una práctica del catálogo, para crear un protocolo a mano.</summary>
public sealed record PracticeDto(string Code, string Name, string Kind);

/// <summary>
/// La configuración (doc 07 §2.6). Equipo, carpeta y espera dependen de la PC y están en appsettings (D29): se
/// muestran, pero no se editan desde la web.
/// </summary>
public sealed record ConfigDto(
    IReadOnlyList<MappingDto> Mappings,
    IReadOnlyList<PracticeDto> Practices,
    string DeviceListenAddress,
    int? DeviceListenPort,
    IReadOnlyList<string> DeviceAllowedAddresses,
    string PdfFolder,
    int PdfPollIntervalSeconds,
    int AwaitingProtocolTimeoutMinutes);

public sealed record MappingUpdateRequest(bool IsActive, int? Decimals);

internal static class ConfigEndpoints
{
    public static void MapConfigEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/config", GetConfigAsync);
        api.MapPut("/config/mapping/{testCode}", UpdateMappingAsync);
    }

    private static async Task<ConfigDto> GetConfigAsync(
        MappingStore mappings,
        IDbContextFactory<LabDbContext> contextFactory,
        Bs200eReceiverOptions device,
        PdfFolderOptions pdfFolder,
        CrossOptions cross,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<TestMapping> tests = await mappings.GetAllAsync(cancellationToken);
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        List<LisPractice> practices = await db.LisPractices.AsNoTracking().OrderBy(p => p.Code).ToListAsync(cancellationToken);

        return new ConfigDto(
            tests.Select(m => new MappingDto(m.TestCode, m.TestName, m.Variant, m.Kind, m.PracticeCode, m.PanelItem, m.IsVerified, m.IsActive, m.Decimals)).ToList(),
            practices.Select(p => new PracticeDto(p.Code, p.Name, p.Kind.ToString())).ToList(),
            device.ListenAddress,
            device.ListenPort,
            device.AllowedAddresses,
            pdfFolder.Folder,
            pdfFolder.PollIntervalSeconds,
            cross.AwaitingProtocolTimeoutMinutes);
    }

    private static async Task<ApiActionResult> UpdateMappingAsync(
        string testCode, MappingUpdateRequest request, MappingStore mappings, HttpContext context, CancellationToken cancellationToken)
    {
        EditOutcome outcome = await mappings.UpdateAsync(testCode, request.IsActive, request.Decimals, ApiResponses.Who(context), cancellationToken);
        return ApiResponses.From(outcome);
    }
}
