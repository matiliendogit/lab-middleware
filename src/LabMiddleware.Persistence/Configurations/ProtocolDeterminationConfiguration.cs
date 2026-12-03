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

        // Escenario 11: xmin cambia con cada UPDATE; si no coincide con el que vio el operador, no se guarda.
        determination.Property(d => d.Version).IsRowVersion();

        determination.HasOne<ReceivedResult>().WithMany().HasForeignKey(d => d.ChosenResultId).OnDelete(DeleteBehavior.Restrict);
    }
}
