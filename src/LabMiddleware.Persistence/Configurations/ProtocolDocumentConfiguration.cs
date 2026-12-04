using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class ProtocolDocumentConfiguration : IEntityTypeConfiguration<ProtocolDocument>
{
    public void Configure(EntityTypeBuilder<ProtocolDocument> document)
    {
        document.ToTable("protocol_document");

        // Un PDF pertenece a un solo protocolo: la clave es el PDF.
        document.HasKey(d => d.PdfDocumentId);

        document.Property(d => d.Relation).HasConversion<string>();

        document.HasOne<PdfDocument>().WithMany().HasForeignKey(d => d.PdfDocumentId).OnDelete(DeleteBehavior.Restrict);
        document.HasOne<Protocol>().WithMany().HasForeignKey(d => d.ProtocolId).OnDelete(DeleteBehavior.Restrict);
    }
}
