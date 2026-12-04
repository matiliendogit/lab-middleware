using System.Text.Json;
using LabMiddleware.Application.Editing;
using LabMiddleware.Persistence.Entities;

namespace LabMiddleware.Persistence;

/// <summary>Cómo se arma un evento de auditoría (doc 03 §5). Lo comparten las ediciones (H9) y la configuración (H10).</summary>
internal static class AuditEvents
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static AuditEvent Create(AuditEntry entry, OperatorContext who, DateTimeOffset now)
    {
        return new AuditEvent
        {
            OccurredAt = now,
            Action = entry.Action,
            EntityType = entry.EntityType,
            EntityId = entry.EntityId,
            BeforeJson = ToJson(entry.Before),
            AfterJson = ToJson(entry.After),
            Origin = ReviewCaseWriter.ByOperator,
            Operator = who.Operator,
            Workstation = who.Workstation,
        };
    }

    private static string? ToJson(object? value)
    {
        return value is null ? null : JsonSerializer.Serialize(value, value.GetType(), JsonOptions);
    }
}
