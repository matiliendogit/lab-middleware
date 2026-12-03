using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class PdfDocumentConfiguration : IEntityTypeConfiguration<PdfDocument>
{
    public void Configure(EntityTypeBuilder<PdfDocument> document)
    {
        document.ToTable("pdf_document");

        // D17: un mismo archivo, copiado o renombrado, se guarda una sola vez.
        document.HasIndex(d => d.Sha256).IsUnique();

        // El cruce (H8) busca los PDF por número de protocolo.
        document.HasIndex(d => d.ProtocolNumber);

        document.Property(d => d.Status).HasConversion<string>();
        document.Property(d => d.OrderJson).HasColumnType("jsonb");
    }
}
