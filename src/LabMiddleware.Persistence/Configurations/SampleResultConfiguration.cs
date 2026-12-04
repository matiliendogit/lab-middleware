using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class SampleResultConfiguration : IEntityTypeConfiguration<SampleResult>
{
    public void Configure(EntityTypeBuilder<SampleResult> link)
    {
        link.ToTable("sample_result");

        // Un resultado está en una sola muestra.
        link.HasKey(l => l.ReceivedResultId);

        link.HasOne<ReceivedResult>().WithMany().HasForeignKey(l => l.ReceivedResultId).OnDelete(DeleteBehavior.Restrict);
        link.HasOne<DeviceSample>().WithMany().HasForeignKey(l => l.DeviceSampleId).OnDelete(DeleteBehavior.Restrict);
    }
}
