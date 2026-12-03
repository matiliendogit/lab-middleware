using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class ProtocolDeterminationConfiguration : IEntityTypeConfiguration<ProtocolDetermination>
{
    public void Configure(EntityTypeBuilder<ProtocolDetermination> determination)
    {
        determination.ToTable("protocol_determination");

        // El cruce busca la determinación por práctica e ítem dentro del protocolo.
        determination.HasIndex(d => new { d.ProtocolId, d.PracticeCode, d.PanelItem });

        determination.Property(d => d.State).HasConversion<string>();
    }
}
