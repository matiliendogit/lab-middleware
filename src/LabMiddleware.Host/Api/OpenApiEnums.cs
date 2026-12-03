using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace LabMiddleware.Host.Api;

/// <summary>
/// Los enums viajan por nombre; el contrato lista esos nombres, así los tipos del front salen como uniones de
/// textos y no como "cualquier texto" (K29).
/// </summary>
internal static class OpenApiEnums
{
    public static Task ListNamesAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        Type type = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
        if (type.IsEnum)
        {
            schema.Enum = Enum.GetNames(type).Select(name => (JsonNode)JsonValue.Create(name)).ToList();
        }

        return Task.CompletedTask;
    }
}