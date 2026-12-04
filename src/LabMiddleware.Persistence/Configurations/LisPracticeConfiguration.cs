using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class LisPracticeConfiguration : IEntityTypeConfiguration<LisPractice>
{
    public void Configure(EntityTypeBuilder<LisPractice> practice)
    {
        practice.ToTable("lis_practice");
        practice.HasKey(p => p.Code);
        practice.Property(p => p.Kind).HasConversion<string>();
    }
}
