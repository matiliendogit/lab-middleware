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

        reviewCase.Property(c => c.ProposalJson).HasColumnType("jsonb");

        // Escenario 11: xmin cambia con cada UPDATE; si no coincide con el que vio el operador, no se guarda.
        reviewCase.Property(c => c.Version).IsRowVersion();

        reviewCase.HasOne<Protocol>().WithMany().HasForeignKey(c => c.ProtocolId).OnDelete(DeleteBehavior.Restrict);
        reviewCase.HasOne<PdfDocument>().WithMany().HasForeignKey(c => c.PdfDocumentId).OnDelete(DeleteBehavior.Restrict);
        reviewCase.HasOne<ReceivedResult>().WithMany().HasForeignKey(c => c.ReceivedResultId).OnDelete(DeleteBehavior.Restrict);
        reviewCase.HasOne<DeviceSample>().WithMany().HasForeignKey(c => c.DeviceSampleId).OnDelete(DeleteBehavior.Restrict);
        reviewCase.HasOne<RawMessage>().WithMany().HasForeignKey(c => c.RawMessageId).OnDelete(DeleteBehavior.Restrict);
        reviewCase.HasOne<ProtocolDetermination>().WithMany().HasForeignKey(c => c.ProtocolDeterminationId).OnDelete(DeleteBehavior.Restrict);
    }
}
