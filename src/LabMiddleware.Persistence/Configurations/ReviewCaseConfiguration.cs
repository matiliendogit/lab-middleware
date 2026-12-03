using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class ReviewCaseConfiguration : IEntityTypeConfiguration<ReviewCase>
{
    public void Configure(EntityTypeBuilder<ReviewCase> reviewCase)
    {
        reviewCase.ToTable("review_case");

        reviewCase.Property(c => c.Status).HasConversion<string>();

        // Un solo caso abierto por tipo y referencias: volver a procesar no lo duplica.
        reviewCase.HasIndex(c => c.SubjectKey).IsUnique().HasFilter("status = 'Open'");

        reviewCase.HasOne<Protocol>().WithMany().HasForeignKey(c => c.ProtocolId).OnDelete(DeleteBehavior.Restrict);
        reviewCase.HasOne<PdfDocument>().WithMany().HasForeignKey(c => c.PdfDocumentId).OnDelete(DeleteBehavior.Restrict);
    }
}
