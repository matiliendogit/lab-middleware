using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class ProtocolConfiguration : IEntityTypeConfiguration<Protocol>
{
    public void Configure(EntityTypeBuilder<Protocol> protocol)
    {
        protocol.ToTable("protocol");

        // D27: el número de protocolo es único y no se reinicia.
        protocol.HasIndex(p => p.Number).IsUnique();

        protocol.Property(p => p.PatientJson).HasColumnType("jsonb");

        protocol.HasMany(p => p.Determinations).WithOne().HasForeignKey(d => d.ProtocolId).OnDelete(DeleteBehavior.Restrict);
    }
}
