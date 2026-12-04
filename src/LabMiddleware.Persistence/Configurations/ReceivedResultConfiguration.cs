using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class ReceivedResultConfiguration : IEntityTypeConfiguration<ReceivedResult>
{
    public void Configure(EntityTypeBuilder<ReceivedResult> result)
    {
        result.ToTable("received_result");

        result.Property(r => r.AutomaticDilution).HasConversion<string>();

        result.HasOne<Device>().WithMany().HasForeignKey(r => r.DeviceId).OnDelete(DeleteBehavior.Restrict);
    }
}
