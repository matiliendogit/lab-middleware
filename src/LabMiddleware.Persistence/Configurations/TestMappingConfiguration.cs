using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class TestMappingConfiguration : IEntityTypeConfiguration<TestMapping>
{
    public void Configure(EntityTypeBuilder<TestMapping> mapping)
    {
        mapping.ToTable("test_mapping");

        // Un código del equipo va a una sola determinación (R27).
        mapping.HasIndex(m => new { m.DeviceId, m.TestCode }).IsUnique();

        mapping.Property(m => m.Kind).HasConversion<string>();

        mapping.HasOne<Device>().WithMany().HasForeignKey(m => m.DeviceId).OnDelete(DeleteBehavior.Restrict);
        mapping.HasOne<LisPractice>().WithMany().HasForeignKey(m => m.PracticeCode).OnDelete(DeleteBehavior.Restrict);

        // Si va a un panel, el ítem tiene que existir. Con PanelItem null (práctica simple) la base no lo controla.
        mapping.HasOne<LisPracticeItem>()
            .WithMany()
            .HasForeignKey(m => new { m.PracticeCode, m.PanelItem })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
