using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class ProtocolPrintConfiguration : IEntityTypeConfiguration<ProtocolPrint>
{
    public void Configure(EntityTypeBuilder<ProtocolPrint> print)
    {
        print.ToTable("protocol_print");

        // Si dos puestos imprimen a la vez, la base rechaza la segunda con la misma versión.
        print.HasIndex(p => new { p.ProtocolId, p.Version }).IsUnique();

        print.HasOne<Protocol>().WithMany().HasForeignKey(p => p.ProtocolId).OnDelete(DeleteBehavior.Restrict);
    }
}
