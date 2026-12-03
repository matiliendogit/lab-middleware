using LabMiddleware.Application.Orders;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>Guarda los PDF leídos en <c>pdf_document</c>. Idempotente por SHA-256 (D17).</summary>
public sealed class ReceivedPdfStore(IDbContextFactory<LabDbContext> contextFactory) : IReceivedPdfStore
{
    public async Task<bool> ExistsAsync(byte[] sha256, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.PdfDocuments.AnyAsync(d => d.Sha256 == sha256, cancellationToken);
    }

    public async Task<bool> SaveAsync(ReceivedPdf pdf, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);

        bool alreadySaved = await db.PdfDocuments.AnyAsync(d => d.Sha256 == pdf.Sha256, cancellationToken);
        if (alreadySaved)
        {
            return false;
        }

        db.PdfDocuments.Add(ToEntity(pdf));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static PdfDocument ToEntity(ReceivedPdf pdf)
    {
        return new PdfDocument
        {
            FileName = pdf.FileName,
            OriginalPath = pdf.OriginalPath,
            Sha256 = pdf.Sha256,
            SizeBytes = pdf.SizeBytes,

            // Npgsql solo guarda horas con zona en UTC; el instante es el mismo.
            ModifiedAt = pdf.ModifiedAt.ToUniversalTime(),
            DetectedAt = pdf.DetectedAt.ToUniversalTime(),
            CopyPath = pdf.CopyPath,
            Status = pdf.Status,
            RejectionReasons = [.. pdf.RejectionReasons],
            RejectionDetail = pdf.RejectionDetail,
            Warnings = [.. pdf.Warnings],
            ProtocolNumber = pdf.Order?.ProtocolNumber,
            OrderJson = pdf.Order is null ? null : ProtocolOrderJson.Serialize(pdf.Order),
        };
    }
}
