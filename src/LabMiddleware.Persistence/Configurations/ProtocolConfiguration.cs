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
        protocol.Property(p => p.Origin).HasConversion<string>();

        // Escenario 11: xmin cambia con cada UPDATE; si no coincide con el que vio el operador, no se guarda.
        protocol.Property(p => p.Version).IsRowVersion();

        protocol.HasMany(p => p.Determinations).WithOne().HasForeignKey(d => d.ProtocolId).OnDelete(DeleteBehavior.Restrict);
    }
}
