using System.Globalization;
using System.Text.Json;
using LabMiddleware.Application.Cross;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>Cómo se guardan los casos de revisión. Lo comparten el cruce (H8) y las acciones del operador (H9).</summary>
internal static class ReviewCaseWriter
{
    public const string BySystem = "System";
    public const string ByOperator = "Operator";

    private static readonly JsonSerializerOptions ProposalJsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Agrega el caso al contexto, salvo que ya haya uno abierto con la misma clave.</summary>
    public static async Task AddIfNotOpenAsync(LabDbContext db, NewReviewCase reviewCase, DateTimeOffset now, CancellationToken cancellationToken)
    {
        string subjectKey = SubjectKeyOf(reviewCase);
        bool alreadyOpen = await db.ReviewCases.AnyAsync(c => c.SubjectKey == subjectKey && c.Status == ReviewCaseStatus.Open, cancellationToken);
        if (alreadyOpen)
        {
            return;
        }

        db.ReviewCases.Add(new ReviewCase
        {
            Type = reviewCase.Type.ToString(),
            Reason = reviewCase.Reason,
            SubjectKey = subjectKey,
            ProtocolId = reviewCase.ProtocolId,
            PdfDocumentId = reviewCase.PdfDocumentId,
            ReceivedResultId = reviewCase.ReceivedResultId,
            DeviceSampleId = reviewCase.DeviceSampleId,
            RawMessageId = reviewCase.RawMessageId,
            ProtocolDeterminationId = reviewCase.DeterminationId,
            ProposalJson = ProposalJsonOf(reviewCase.Proposal),
            Status = ReviewCaseStatus.Open,
            OpenedBy = BySystem,
            CreatedAt = now,
        });
    }

    /// <summary>
    /// Un caso por determinación y tipo. Si ya estaba abierto (llega un tercer resultado), se actualiza su propuesta.
    /// Un duplicado reemplaza a los otros casos abiertos de la misma determinación (dilución a confirmar, criterio de
    /// la LDL): el duplicado ya muestra todos los resultados con la preselección que corresponde (doc 06 §6.2, §6bis).
    /// </summary>
    public static async Task OpenOrUpdateDeterminationCaseAsync(
        LabDbContext db, long determinationId, DeterminationCase determinationCase, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (determinationCase.Type == ReviewCaseType.Duplicate)
        {
            string duplicateType = ReviewCaseType.Duplicate.ToString();
            await db.ReviewCases
                .Where(c => c.ProtocolDeterminationId == determinationId && c.Type != duplicateType && c.Status == ReviewCaseStatus.Open)
                .ExecuteUpdateAsync(
                    update => update
                        .SetProperty(c => c.Status, ReviewCaseStatus.Superseded)
                        .SetProperty(c => c.ClosedAt, now)
                    .SetProperty(c => c.ClosedBy, BySystem),
                    cancellationToken);
        }

        var reviewCase = new NewReviewCase(determinationCase.Type, determinationCase.Reason, DeterminationId: determinationId, Proposal: determinationCase.Proposal);
        string subjectKey = SubjectKeyOf(reviewCase);
        ReviewCase? open = await db.ReviewCases.SingleOrDefaultAsync(c => c.SubjectKey == subjectKey && c.Status == ReviewCaseStatus.Open, cancellationToken);
        if (open is null)
        {
            await AddIfNotOpenAsync(db, reviewCase, now, cancellationToken);
            return;
        }

        open.Reason = reviewCase.Reason;
        open.ProposalJson = ProposalJsonOf(reviewCase.Proposal);
    }

    /// <summary>Tipo y referencias en un texto, por ejemplo "Duplicate:protocol=-:pdf=-:result=-:sample=-:message=-:determination=8".</summary>
    public static string SubjectKeyOf(NewReviewCase reviewCase)
    {
        return $"{reviewCase.Type}"
            + $":protocol={IdText(reviewCase.ProtocolId)}"
            + $":pdf={IdText(reviewCase.PdfDocumentId)}"
            + $":result={IdText(reviewCase.ReceivedResultId)}"
            + $":sample={IdText(reviewCase.DeviceSampleId)}"
            + $":message={IdText(reviewCase.RawMessageId)}"
            + $":determination={IdText(reviewCase.DeterminationId)}";
    }

    public static string? ProposalJsonOf(CaseProposal? proposal)
    {
        return proposal is null ? null : JsonSerializer.Serialize(proposal, ProposalJsonOptions);
    }

    public static CaseProposal? ProposalOf(string? proposalJson)
    {
        return proposalJson is null ? null : JsonSerializer.Deserialize<CaseProposal>(proposalJson, ProposalJsonOptions);
    }

    private static string IdText(long? id)
    {
        return id?.ToString(CultureInfo.InvariantCulture) ?? "-";
    }
}
