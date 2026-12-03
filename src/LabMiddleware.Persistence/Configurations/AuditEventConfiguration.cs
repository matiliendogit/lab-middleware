using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> auditEvent)
    {
        auditEvent.ToTable("audit_event");
        auditEvent.Property(e => e.BeforeJson).HasColumnType("jsonb");
        auditEvent.Property(e => e.AfterJson).HasColumnType("jsonb");

        // El historial de una entidad se busca por ella.
        auditEvent.HasIndex(e => new { e.EntityType, e.EntityId });
    }
}
