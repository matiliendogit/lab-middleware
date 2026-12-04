namespace LabMiddleware.Host.Api;

/// <summary>
/// La API REST que usa el front (D31; doc 11, H10a), toda bajo /api. Un archivo por pantalla de doc 07. Los endpoints
/// solo traducen: las reglas están en los servicios de Application y en el dominio (regla 13 de CLAUDE.md).
/// </summary>
internal static class ApiEndpoints
{
    public static void MapLabApi(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder api = app.MapGroup("/api");
        api.MapStatusEndpoints();
        api.MapProtocolEndpoints();
        api.MapSheetEndpoints();
        api.MapResultEndpoints();
        api.MapCaseEndpoints();
        api.MapSampleEndpoints();
        api.MapConfigEndpoints();
    }
}