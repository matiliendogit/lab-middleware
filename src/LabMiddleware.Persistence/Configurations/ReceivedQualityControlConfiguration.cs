using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class ReceivedQualityControlConfiguration : IEntityTypeConfiguration<ReceivedQualityControl>
{
    public void Configure(EntityTypeBuilder<ReceivedQualityControl> control)
    {
        // Tabla aparte, para que un control nunca se mezcle con resultados de pacientes (R15).
        control.ToTable("received_quality_control");

        control.HasOne<Device>().WithMany().HasForeignKey(c => c.DeviceId).OnDelete(DeleteBehavior.Restrict);
    }
}
