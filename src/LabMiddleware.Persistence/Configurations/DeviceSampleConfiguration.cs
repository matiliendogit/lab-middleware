using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class DeviceSampleConfiguration : IEntityTypeConfiguration<DeviceSample>
{
    public void Configure(EntityTypeBuilder<DeviceSample> sample)
    {
        sample.ToTable("device_sample");

        // R21: la clave de la muestra. No se repite.
        sample.HasIndex(s => new { s.DeviceId, s.SampleNumber, s.SampleTimeText, s.IdentificationText }).IsUnique();

        sample.HasOne<Device>().WithMany().HasForeignKey(s => s.DeviceId).OnDelete(DeleteBehavior.Restrict);
    }
}
