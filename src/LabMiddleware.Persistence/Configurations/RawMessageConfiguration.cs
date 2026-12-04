using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class RawMessageConfiguration : IEntityTypeConfiguration<RawMessage>
{
    public void Configure(EntityTypeBuilder<RawMessage> message)
    {
        message.ToTable("raw_message");

        // Idempotencia (doc 02 §4): un registro del diario se guarda una sola vez.
        message.HasIndex(m => new { m.DeviceId, m.JournalFile, m.JournalOffset }).IsUnique();

        message.Property(m => m.ParseStatus).HasConversion<string>();

        message.HasOne<Device>().WithMany().HasForeignKey(m => m.DeviceId).OnDelete(DeleteBehavior.Restrict);
        message.HasOne<DeviceConnection>().WithMany().HasForeignKey(m => m.ConnectionId).OnDelete(DeleteBehavior.Restrict);

        message.HasMany(m => m.Results).WithOne().HasForeignKey(r => r.RawMessageId).OnDelete(DeleteBehavior.Restrict);
        message.HasOne(m => m.QualityControl)
            .WithOne()
            .HasForeignKey<ReceivedQualityControl>(c => c.RawMessageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
