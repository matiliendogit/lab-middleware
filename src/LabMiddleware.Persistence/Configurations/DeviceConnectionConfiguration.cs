using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class DeviceConnectionConfiguration : IEntityTypeConfiguration<DeviceConnection>
{
    public void Configure(EntityTypeBuilder<DeviceConnection> connection)
    {
        connection.ToTable("device_connection");

        // El id viene del diario, no lo genera la base.
        connection.Property(c => c.Id).ValueGeneratedNever();

        // Nada se borra en cascada sin querer: la purga (H12) borra cada tabla a propósito.
        connection.HasOne<Device>().WithMany().HasForeignKey(c => c.DeviceId).OnDelete(DeleteBehavior.Restrict);
    }
}
