using System.Text.Json;
using LabMiddleware.Application.Orders;
using LabMiddleware.Domain.Catalog;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Domain.Samples;
using Microsoft.Extensions.Logging;

namespace LabMiddleware.Application.Cross;

/// <summary>
/// El núcleo del cruce (doc 06). Cada <see cref="PassInterval"/> mira la base y procesa lo pendiente: convierte los PDF
/// nuevos en protocolos (H8a), agrupa los resultados en muestras y los cruza con sus protocolos (H8b). Va aparte del
/// receptor, así que nunca demora un ACK (R11).
/// Como todo se decide mirando la base, el orden de llegada no importa (R16) y un reinicio retoma solo.
/// </summary>
public sealed class CrossWorker(ICrossStore store, CrossOptions options, TimeProvider timeProvider, ILogger<CrossWorker> logger)
{
    public static readonly TimeSpan PassInterval = TimeSpan.FromSeconds(5);

    private readonly TimeSpan _awaitingTimeout = TimeSpan.FromMinutes(options.AwaitingProtocolTimeoutMinutes);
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
            // El orden importa dentro de la vuelta: primero los protocolos, después las muestras y recién ahí el cruce.
            await ProcessNewPdfsAsync(cancellationToken);
            await OpenUninterpretableMessageCasesAsync(cancellationToken);
            await GroupNewResultsAsync(cancellationToken);
            await CrossPendingResultsAsync(cancellationToken);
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

        // Un protocolo creado a mano (H9b) no tiene pedido del PDF para comparar: el operador revisa que coincidan.
        if (existing.SourceOrder is null)
        {
            var manualCase = new NewReviewCase(
                ReviewCaseType.ProtocolReprintedWithChanges,
                "Llegó el PDF de un protocolo creado a mano: revisar que el pedido coincida. El protocolo no se cambió.",
                existing.Id,
                pdfDocumentId);
            await store.RegisterReprintAsync(pdfDocumentId, existing.Id, ProtocolDocumentRelation.ChangedContent, manualCase, cancellationToken);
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

        List<string> unknownCodes = ProtocolExpander.UnknownPracticeCodes(determinations);
        if (unknownCodes.Count > 0)
        {
            // Doc 05 §6: se guarda igual y se avisa para completar el catálogo. El protocolo lo completa la base.
            string reason = "Prácticas que no están en el catálogo: " + string.Join(", ", unknownCodes) + ".";
            cases.Add(new NewReviewCase(ReviewCaseType.UnknownPractice, reason, PdfDocumentId: pdfDocumentId));
        }

        await store.CreateProtocolAsync(new NewProtocol(pdfDocumentId, order, determinations, cases), cancellationToken);
        logger.LogInformation("Protocolo {Number} creado con {Count} determinaciones.", order.ProtocolNumber, determinations.Count);
    }

    /// <summary>Doc 04 §3: un mensaje que no se pudo interpretar se respondió igual, así que solo lo muestra este caso.</summary>
    private async Task OpenUninterpretableMessageCasesAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<long> messageIds = await store.GetUninterpretedMessagesWithoutCaseAsync(cancellationToken);
        foreach (long messageId in messageIds)
        {
            var reviewCase = new NewReviewCase(ReviewCaseType.UninterpretableMessage, "El mensaje del equipo no se pudo interpretar.", RawMessageId: messageId);
            await store.OpenCaseAsync(reviewCase, cancellationToken);
        }
    }

    /// <summary>
    /// R21: cada resultado va a la muestra con su misma clave; si no existe, se crea. Al crearla se abren sus casos:
    /// grupo inconsistente, o un PID-5 que no se puede usar solo (R20, D25, D26).
    /// </summary>
    private async Task GroupNewResultsAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<UngroupedResult> results = await store.GetUngroupedResultsAsync(cancellationToken);
        foreach (UngroupedResult result in results)
        {
            long? sampleId = await store.FindSampleAsync(result.Sample, cancellationToken);
            if (sampleId is null)
            {
                IReadOnlyList<SampleKey> sameNumber = await store.GetSamplesWithNumberAsync(result.Sample.DeviceId, result.Sample.SampleNumber, cancellationToken);
                List<NewReviewCase> cases = CasesForNewSample(result, sameNumber);
                sampleId = await store.CreateSampleAsync(result.Sample, cases, cancellationToken);
            }

            await store.LinkResultToSampleAsync(result.ResultId, sampleId.Value, cancellationToken);
        }
    }

    private static List<NewReviewCase> CasesForNewSample(UngroupedResult result, IReadOnlyList<SampleKey> sameNumber)
    {
        var cases = new List<NewReviewCase>();

        if (SampleGrouping.IsInconsistent(result.Sample, sameNumber))
        {
            string reason = $"Ya hay otra muestra {result.Sample.SampleNumber} del mismo día con otra hora u otro PID-5.";
            cases.Add(new NewReviewCase(ReviewCaseType.InconsistentGroup, reason));
        }

        // Más de 3 protocolos es solo un aviso: los protocolos se leyeron igual (doc 04 §4.1).
        List<SampleIdentificationIssue> blocking = result.IdentificationIssues
            .Where(issue => issue != SampleIdentificationIssue.MoreThanThreeProtocols)
            .ToList();
        if (blocking.Count > 0)
        {
            string reason = $"El PID-5 \"{result.Sample.IdentificationText}\" no se puede usar solo: {string.Join(", ", blocking)}.";
            cases.Add(new NewReviewCase(ReviewCaseType.IdentificationToReview, reason));
        }

        return cases;
    }

    /// <summary>
    /// Cruza cada resultado pendiente con su protocolo (doc 06 §3). Los protocolos se leen de nuevo por resultado:
    /// así un resultado ve lo que asignó el anterior en la misma vuelta (por ejemplo, para detectar un duplicado).
    /// </summary>
    private async Task CrossPendingResultsAsync(CancellationToken cancellationToken)
    {
        await store.SupersedeCasesWithNewProtocolsAsync(cancellationToken);

        IReadOnlyList<ResultToCross> results = await store.GetPendingResultsAsync(cancellationToken);
        if (results.Count == 0)
        {
            return;
        }

        Catalogs catalogs = await store.LoadCatalogsAsync(cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();

        foreach (ResultToCross result in results)
        {
            IReadOnlyList<CandidateProtocol> protocols = await store.GetCandidateProtocolsAsync(result.Identification.Protocols, cancellationToken);
            CrossDecision decision = CrossRules.Evaluate(result, catalogs.Tests, protocols, now, _awaitingTimeout);
            await ApplyAsync(result, decision, catalogs, cancellationToken);
        }
    }

    private async Task ApplyAsync(ResultToCross result, CrossDecision decision, Catalogs catalogs, CancellationToken cancellationToken)
    {
        switch (decision)
        {
            case AwaitProtocol:
                return;
            case OpenResultCase opened:
                CaseProposal proposal = opened.Proposal;
                if (opened.Type == ReviewCaseType.ProtocolNotFound)
                {
                    proposal = proposal with { Suggestions = await SuggestSimilarProtocolsAsync(result, catalogs, cancellationToken) };
                }

                var reviewCase = new NewReviewCase(opened.Type, opened.Reason, ReceivedResultId: result.ResultId, Proposal: proposal);
                await store.OpenCaseAsync(reviewCase, cancellationToken);
                return;
            case AssignResult assignment:
                await store.AssignAsync(result.ResultId, assignment, cancellationToken);
                return;
            default:
                throw new InvalidOperationException($"Decisión del cruce desconocida: {decision.GetType().Name}.");
        }
    }

    /// <summary>
    /// Doc 06 §4 y escenario 3: si el protocolo tipeado no aparece, se sugieren los protocolos con número parecido
    /// (un dígito distinto, invertido, de más o de menos), con sus motivos. Nunca se aplican solos.
    /// </summary>
    private async Task<List<ProtocolSuggestion>> SuggestSimilarProtocolsAsync(ResultToCross result, Catalogs catalogs, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> allNumbers = await store.GetProtocolNumbersAsync(cancellationToken);

        var similarNumbers = new List<string>();
        foreach (string existing in allNumbers)
        {
            bool isSimilar = result.Identification.Protocols.Any(typed => ProtocolNumberSimilarity.AreSimilar(typed, existing));
            if (isSimilar)
            {
                similarNumbers.Add(existing);
            }
        }

        IReadOnlyList<CandidateProtocol> similarProtocols = await store.GetCandidateProtocolsAsync(similarNumbers, cancellationToken);
        MappedTest? test = catalogs.Tests.Resolve(result.TestCode).Test;
        return ProtocolSuggestions.Build(result, test, similarProtocols);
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
