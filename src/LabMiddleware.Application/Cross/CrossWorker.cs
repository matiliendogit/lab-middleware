using System.Text.Json;
using LabMiddleware.Application.Orders;
using LabMiddleware.Domain.Protocols;
using Microsoft.Extensions.Logging;

namespace LabMiddleware.Application.Cross;

/// <summary>
/// El núcleo del cruce (doc 06). Cada <see cref="PassInterval"/> mira la base y procesa lo pendiente: hoy, convierte
/// los PDF nuevos en protocolos virtuales (H8a). Va aparte del receptor, así que nunca demora un ACK (R11).
/// Como todo se decide mirando la base, el orden de llegada no importa (R16) y un reinicio retoma solo.
/// </summary>
public sealed class CrossWorker(ICrossStore store, TimeProvider timeProvider, ILogger<CrossWorker> logger)
{
    public static readonly TimeSpan PassInterval = TimeSpan.FromSeconds(5);

    private bool _isFailing;

    /// <summary>Procesa hasta que se cancela. Si la base falla, reintenta en la vuelta siguiente.</summary>
    public async Task RunAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Cruce iniciado: una vuelta cada {Seconds} s.", PassInterval.TotalSeconds);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await ProcessPendingAsync(stoppingToken);
                await Task.Delay(PassInterval, timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Cruce detenido.");
        }
    }

    /// <summary>Una vuelta. Devuelve false si algo falló; el error queda registrado y se reintenta.</summary>
    public async Task<bool> ProcessPendingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ProcessNewPdfsAsync(cancellationToken);
            ReportRecoveredIfItWasFailing();
            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // No se traga: queda registrado. Lo más común es que la base no responda.
            ReportFailure(exception);
            return false;
        }
    }

    /// <summary>Cada PDF nuevo crea un protocolo, repite uno que ya existe, o abre un caso si se rechazó.</summary>
    private async Task ProcessNewPdfsAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<PdfToProcess> pdfs = await store.GetUnprocessedPdfsAsync(cancellationToken);
        if (pdfs.Count == 0)
        {
            return;
        }

        Catalogs catalogs = await store.LoadCatalogsAsync(cancellationToken);
        foreach (PdfToProcess pdf in pdfs)
        {
            if (pdf.Order is null)
            {
                string reasons = string.Join(", ", pdf.RejectionReasons);
                await store.OpenCaseAsync(new NewReviewCase(ReviewCaseType.PdfRejected, reasons, PdfDocumentId: pdf.PdfDocumentId), cancellationToken);
                continue;
            }

            await ProcessAcceptedPdfAsync(pdf.PdfDocumentId, pdf.Order, catalogs, cancellationToken);
        }
    }

    private async Task ProcessAcceptedPdfAsync(long pdfDocumentId, ProtocolOrder order, Catalogs catalogs, CancellationToken cancellationToken)
    {
        ExistingProtocol? existing = await store.FindProtocolAsync(order.ProtocolNumber, cancellationToken);
        if (existing is null)
        {
            await CreateProtocolAsync(pdfDocumentId, order, catalogs, cancellationToken);
            return;
        }

        // Doc 05 §6: otra impresión del mismo protocolo. No se pisa nada de lo que ya existe.
        if (HasSameRequest(existing.SourceOrder, order))
        {
            await store.RegisterReprintAsync(pdfDocumentId, existing.Id, ProtocolDocumentRelation.SameContent, null, cancellationToken);
            return;
        }

        var reprintCase = new NewReviewCase(
            ReviewCaseType.ProtocolReprintedWithChanges,
            "Se reimprimió el protocolo con un pedido distinto. El protocolo no se cambió.",
            existing.Id,
            pdfDocumentId);
        await store.RegisterReprintAsync(pdfDocumentId, existing.Id, ProtocolDocumentRelation.ChangedContent, reprintCase, cancellationToken);
    }

    private async Task CreateProtocolAsync(long pdfDocumentId, ProtocolOrder order, Catalogs catalogs, CancellationToken cancellationToken)
    {
        var requested = new List<RequestedPractice>();
        foreach (OrderedPractice practice in order.Practices)
        {
            requested.Add(new RequestedPractice(practice.Code, practice.Name));
        }

        List<ExpandedDetermination> determinations = ProtocolExpander.Expand(requested, catalogs.Practices, catalogs.Tests);
        var cases = new List<NewReviewCase>();

        List<string> unknownCodes = FindUnknownPracticeCodes(determinations);
        if (unknownCodes.Count > 0)
        {
            // Doc 05 §6: se guarda igual y se avisa para completar el catálogo. El protocolo lo completa la base.
            string reason = "Prácticas que no están en el catálogo: " + string.Join(", ", unknownCodes) + ".";
            cases.Add(new NewReviewCase(ReviewCaseType.UnknownPractice, reason, PdfDocumentId: pdfDocumentId));
        }

        await store.CreateProtocolAsync(new NewProtocol(pdfDocumentId, order, determinations, cases), cancellationToken);
        logger.LogInformation("Protocolo {Number} creado con {Count} determinaciones.", order.ProtocolNumber, determinations.Count);
    }

    private static List<string> FindUnknownPracticeCodes(List<ExpandedDetermination> determinations)
    {
        var codes = new List<string>();
        foreach (ExpandedDetermination determination in determinations)
        {
            if (determination.State == DeterminationState.UnknownPractice)
            {
                codes.Add(determination.PracticeCode);
            }
        }

        return codes;
    }

    /// <summary>
    /// Se compara todo lo pedido salvo la hora: no se sabe si es la de impresión (doc 05 §2.2), y si lo fuera, toda
    /// reimpresión parecería un cambio. Se compara como JSON porque el pedido tiene listas adentro.
    /// </summary>
    private static bool HasSameRequest(ProtocolOrder previous, ProtocolOrder reprint)
    {
        string previousRequest = JsonSerializer.Serialize(previous with { TimeText = string.Empty });
        string reprintRequest = JsonSerializer.Serialize(reprint with { TimeText = string.Empty });
        return previousRequest == reprintRequest;
    }

    /// <summary>Se registra una vez al empezar a fallar, no en cada vuelta.</summary>
    private void ReportFailure(Exception exception)
    {
        if (_isFailing)
        {
            return;
        }

        _isFailing = true;
        logger.LogError(exception, "El cruce falló. Se reintenta cada {Seconds} s; la recepción sigue igual (R11).", PassInterval.TotalSeconds);
    }

    private void ReportRecoveredIfItWasFailing()
    {
        if (!_isFailing)
        {
            return;
        }

        _isFailing = false;
        logger.LogInformation("El cruce volvió a andar.");
    }
}
