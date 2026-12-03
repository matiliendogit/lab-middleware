using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public const int Bs200eId = 1;

    public void Configure(EntityTypeBuilder<Device> device)
    {
        device.ToTable("device");
        device.Property(d => d.Id).ValueGeneratedNever();
        device.HasIndex(d => d.Name).IsUnique();

        // Hoy hay un solo equipo; los que se sumen llegan con su adaptador (doc 02 §7).
        device.HasData(new Device { Id = Bs200eId, Name = "BS-200E", Adapter = "Bs200e", Active = true });
    }
}
