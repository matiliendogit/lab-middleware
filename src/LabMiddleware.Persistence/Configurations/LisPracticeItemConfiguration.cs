using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class LisPracticeItemConfiguration : IEntityTypeConfiguration<LisPracticeItem>
{
    public void Configure(EntityTypeBuilder<LisPracticeItem> item)
    {
        item.ToTable("lis_practice_item");
        item.HasKey(i => new { i.PracticeCode, i.Name });

        item.HasOne<LisPractice>().WithMany().HasForeignKey(i => i.PracticeCode).OnDelete(DeleteBehavior.Restrict);
    }
}
