using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>Lo que se borra en una purga, ya decidido.</summary>
internal sealed class PurgeSelection
{
    public List<long> CaseIds { get; init; } = [];
    public List<long> ProtocolIds { get; init; } = [];
    public List<long> DeterminationIds { get; init; } = [];
    public List<long> ResultIds { get; init; } = [];
    public List<long> MessageIds { get; init; } = [];
    public List<long> SampleIds { get; init; } = [];
    public List<long> PdfIds { get; init; } = [];
    public List<Guid> ConnectionIds { get; init; } = [];
    public List<string> JournalFiles { get; init; } = [];
    public List<string> PdfCopyPaths { get; init; } = [];
    public int OverdueCount { get; init; }
}

/// <summary>
/// Decide qué se purga (doc 03 §6). La "última actividad" se calcula acá con las fechas que ya existen, en lugar de
/// guardarla en cada escritura. Lee todo lo que hay en la base: con la retención de 24 a 48 h son pocas filas.
/// </summary>
internal static class PurgeSelector
{
    private sealed record CaseRow(long Id, bool IsOpen, long? ProtocolId, long? DeterminationId, long? ResultId, long? SampleId, long? MessageId, long? PdfId, DateTimeOffset CreatedAt, DateTimeOffset? ClosedAt);

    private sealed record ResultRow(long Id, long MessageId, DateTimeOffset ReceivedAt);

    private sealed record AssignmentRow(long ResultId, long DeterminationId, bool IsCurrent, DateTimeOffset CreatedAt);

    private sealed record MessageRow(long Id, Guid ConnectionId, string JournalFile, DateTimeOffset ReceivedAt);

    /// <summary>Todo lo que hace falta para decidir, leído una sola vez.</summary>
    private sealed class Snapshot
    {
        public required List<CaseRow> Cases { get; init; }
        public required List<ResultRow> Results { get; init; }
        public required List<AssignmentRow> Assignments { get; init; }
        public required List<SampleResult> SampleLinks { get; init; }
        public required List<DeviceSample> Samples { get; init; }
        public required List<ProtocolDetermination> Determinations { get; init; }
        public required List<Protocol> Protocols { get; init; }
        public required List<ProtocolDocument> ProtocolDocuments { get; init; }
        public required List<ProtocolPrint> Prints { get; init; }
        public required List<PdfDocument> Pdfs { get; init; }
        public required List<MessageRow> Messages { get; init; }
        public required List<DeviceConnection> Connections { get; init; }
        public required Dictionary<long, DateTimeOffset> LastVersionByResult { get; init; }
    }

    public static async Task<PurgeSelection> SelectAsync(LabDbContext db, PurgeRequest request, CancellationToken cancellationToken)
    {
        Snapshot data = await ReadAsync(db, cancellationToken);
        DateTimeOffset cutoff = request.Cutoff;

        HashSet<long> protectedResults = ProtectedResults(data);
        HashSet<long> openProtocols = OpenProtocols(data);
        HashSet<long> oldPdfs = OldEnoughPdfs(data, request);

        // Cada vuelta puede sacar protocolos (un resultado suyo quedó por su archivo del diario), y eso puede sacar
        // resultados y mensajes. Solo achica, así que termina.
        HashSet<long> protocols = CandidateProtocols(data, cutoff, protectedResults, openProtocols, oldPdfs);
        HashSet<long> messages;
        HashSet<long> results;
        while (true)
        {
            HashSet<long> candidateResults = CandidateResults(data, cutoff, protectedResults, protocols);
            messages = MessagesOfWholeJournalFiles(data, cutoff, candidateResults);
            results = data.Results.Where(r => messages.Contains(r.MessageId)).Select(r => r.Id).ToHashSet();

            HashSet<long> stillPurgeable = protocols.Where(p => CurrentResultsOf(data, p).All(results.Contains)).ToHashSet();
            if (stillPurgeable.Count == protocols.Count)
            {
                break;
            }

            protocols = stillPurgeable;
        }

        HashSet<long> determinations = data.Determinations.Where(d => protocols.Contains(d.ProtocolId)).Select(d => d.Id).ToHashSet();
        HashSet<long> samples = PurgeableSamples(data, cutoff, results);
        HashSet<long> pdfs = PurgeablePdfs(data, oldPdfs, protocols);
        List<MessageRow> purgedMessages = data.Messages.Where(m => messages.Contains(m.Id)).ToList();

        return new PurgeSelection
        {
            CaseIds = ClosedCasesAbout(data, protocols, determinations, results, samples, messages, pdfs),
            ProtocolIds = protocols.ToList(),
            DeterminationIds = determinations.ToList(),
            ResultIds = results.ToList(),
            MessageIds = messages.ToList(),
            SampleIds = samples.ToList(),
            PdfIds = pdfs.ToList(),
            ConnectionIds = PurgeableConnections(data, cutoff, messages),
            JournalFiles = purgedMessages.Select(m => m.JournalFile).Distinct().ToList(),
            PdfCopyPaths = data.Pdfs.Where(p => pdfs.Contains(p.Id)).Select(p => p.CopyPath).ToList(),
            OverdueCount = data.Results.Count(r => protectedResults.Contains(r.Id) && r.ReceivedAt < cutoff),
        };
    }

    private static async Task<Snapshot> ReadAsync(LabDbContext db, CancellationToken cancellationToken)
    {
        List<CaseRow> cases = await db.ReviewCases
            .Select(c => new CaseRow(c.Id, c.Status == ReviewCaseStatus.Open, c.ProtocolId, c.ProtocolDeterminationId, c.ReceivedResultId, c.DeviceSampleId, c.RawMessageId, c.PdfDocumentId, c.CreatedAt, c.ClosedAt))
            .ToListAsync(cancellationToken);
        List<ResultRow> results = await (
            from result in db.ReceivedResults
            join message in db.RawMessages on result.RawMessageId equals message.Id
            select new ResultRow(result.Id, message.Id, message.ReceivedAt))
            .ToListAsync(cancellationToken);
        List<AssignmentRow> assignments = await db.ResultAssignments
            .Select(a => new AssignmentRow(a.ReceivedResultId, a.ProtocolDeterminationId, a.IsCurrent, a.CreatedAt))
            .ToListAsync(cancellationToken);
        List<MessageRow> messages = await db.RawMessages
            .Select(m => new MessageRow(m.Id, m.ConnectionId, m.JournalFile, m.ReceivedAt))
            .ToListAsync(cancellationToken);
        var lastVersions = await db.ResultValueVersions
            .GroupBy(v => v.ReceivedResultId)
            .Select(g => new { ResultId = g.Key, Last = g.Max(v => v.CreatedAt) })
            .ToListAsync(cancellationToken);

        return new Snapshot
        {
            Cases = cases,
            Results = results,
            Assignments = assignments,
            SampleLinks = await db.SampleResults.AsNoTracking().ToListAsync(cancellationToken),
            Samples = await db.DeviceSamples.AsNoTracking().ToListAsync(cancellationToken),
            Determinations = await db.ProtocolDeterminations.AsNoTracking().ToListAsync(cancellationToken),
            Protocols = await db.Protocols.AsNoTracking().ToListAsync(cancellationToken),
            ProtocolDocuments = await db.ProtocolDocuments.AsNoTracking().ToListAsync(cancellationToken),
            Prints = await db.ProtocolPrints.AsNoTracking().ToListAsync(cancellationToken),
            Pdfs = await db.PdfDocuments.AsNoTracking().ToListAsync(cancellationToken),
            Messages = messages,
            Connections = await db.Connections.AsNoTracking().ToListAsync(cancellationToken),
            LastVersionByResult = lastVersions.ToDictionary(v => v.ResultId, v => v.Last),
        };
    }

    /// <summary>
    /// D20: nunca se purga lo sin resolver. Un resultado está resuelto si tiene una asignación vigente o si un caso
    /// sobre él ya se cerró (por ejemplo, descartado). Lo que sigue esperando protocolo no tiene ninguna de las dos.
    /// </summary>
    private static HashSet<long> ProtectedResults(Snapshot data)
    {
        var inOpenCase = new HashSet<long>();
        var inClosedCase = new HashSet<long>();
        foreach (CaseRow reviewCase in data.Cases)
        {
            HashSet<long> target = reviewCase.IsOpen ? inOpenCase : inClosedCase;
            target.UnionWith(ResultsOfCase(data, reviewCase));
        }

        var assigned = data.Assignments.Where(a => a.IsCurrent).Select(a => a.ResultId).ToHashSet();
        var protectedResults = new HashSet<long>(inOpenCase);
        foreach (ResultRow result in data.Results)
        {
            bool isResolved = assigned.Contains(result.Id) || inClosedCase.Contains(result.Id);
            if (!isResolved)
            {
                protectedResults.Add(result.Id);
            }
        }

        return protectedResults;
    }

    /// <summary>Los resultados de los que trata un caso: el suyo, los de su muestra o los de su mensaje.</summary>
    private static IEnumerable<long> ResultsOfCase(Snapshot data, CaseRow reviewCase)
    {
        if (reviewCase.ResultId is long resultId)
        {
            yield return resultId;
        }

        if (reviewCase.SampleId is long sampleId)
        {
            foreach (SampleResult link in data.SampleLinks.Where(l => l.DeviceSampleId == sampleId))
            {
                yield return link.ReceivedResultId;
            }
        }

        if (reviewCase.MessageId is long messageId)
        {
            foreach (ResultRow result in data.Results.Where(r => r.MessageId == messageId))
            {
                yield return result.Id;
            }
        }
    }

    private static HashSet<long> OpenProtocols(Snapshot data)
    {
        var open = new HashSet<long>();
        foreach (CaseRow reviewCase in data.Cases.Where(c => c.IsOpen))
        {
            if (reviewCase.ProtocolId is long protocolId)
            {
                open.Add(protocolId);
            }

            ProtocolDetermination? determination = data.Determinations.FirstOrDefault(d => d.Id == reviewCase.DeterminationId);
            if (determination is not null)
            {
                open.Add(determination.ProtocolId);
            }
        }

        return open;
    }

    /// <summary>
    /// Un PDF se puede borrar si es viejo y el sondeo ya no lo vuelve a tomar: si no, al borrarlo se cargaría de nuevo
    /// como un protocolo nuevo. Un PDF con un caso abierto (rechazado) espera al operador.
    /// </summary>
    private static HashSet<long> OldEnoughPdfs(Snapshot data, PurgeRequest request)
    {
        var withOpenCase = data.Cases.Where(c => c.IsOpen && c.PdfId is not null).Select(c => c.PdfId!.Value).ToHashSet();
        return data.Pdfs
            .Where(p => p.DetectedAt < request.Cutoff && p.ModifiedAt < request.PdfFolderCutoff && !withOpenCase.Contains(p.Id))
            .Select(p => p.Id)
            .ToHashSet();
    }

    private static HashSet<long> CandidateProtocols(
        Snapshot data, DateTimeOffset cutoff, HashSet<long> protectedResults, HashSet<long> openProtocols, HashSet<long> oldPdfs)
    {
        var candidates = new HashSet<long>();
        foreach (Protocol protocol in data.Protocols)
        {
            bool isInactive = LastActivityOf(data, protocol) < cutoff;
            bool hasProtectedResult = CurrentResultsOf(data, protocol.Id).Any(protectedResults.Contains);
            bool pdfsCanGo = data.ProtocolDocuments.Where(d => d.ProtocolId == protocol.Id).All(d => oldPdfs.Contains(d.PdfDocumentId));

            if (isInactive && !openProtocols.Contains(protocol.Id) && !hasProtectedResult && pdfsCanGo)
            {
                candidates.Add(protocol.Id);
            }
        }

        return candidates;
    }

    /// <summary>
    /// Doc 03 §6: la última vez que el protocolo se creó, se editó, recibió o perdió un resultado, se editó un valor
    /// suyo, llegó otra impresión de su PDF, se imprimió su hoja o se abrió o cerró un caso sobre él.
    /// </summary>
    private static DateTimeOffset LastActivityOf(Snapshot data, Protocol protocol)
    {
        HashSet<long> determinationIds = data.Determinations.Where(d => d.ProtocolId == protocol.Id).Select(d => d.Id).ToHashSet();
        List<long> currentResults = CurrentResultsOf(data, protocol.Id);

        var moments = new List<DateTimeOffset> { protocol.CreatedAt, protocol.NumberSetAt };
        moments.AddRange(data.Assignments.Where(a => determinationIds.Contains(a.DeterminationId)).Select(a => a.CreatedAt));
        moments.AddRange(data.Results.Where(r => currentResults.Contains(r.Id)).Select(r => r.ReceivedAt));
        moments.AddRange(currentResults.Where(data.LastVersionByResult.ContainsKey).Select(id => data.LastVersionByResult[id]));
        moments.AddRange(data.Prints.Where(p => p.ProtocolId == protocol.Id).Select(p => p.PrintedAt));
        moments.AddRange(data.ProtocolDocuments.Where(d => d.ProtocolId == protocol.Id).Select(d => d.CreatedAt));

        IEnumerable<CaseRow> cases = data.Cases.Where(c =>
            c.ProtocolId == protocol.Id || (c.DeterminationId is long id && determinationIds.Contains(id)));
        foreach (CaseRow reviewCase in cases)
        {
            moments.Add(reviewCase.ClosedAt ?? reviewCase.CreatedAt);
        }

        return moments.Max();
    }

    private static List<long> CurrentResultsOf(Snapshot data, long protocolId)
    {
        HashSet<long> determinationIds = data.Determinations.Where(d => d.ProtocolId == protocolId).Select(d => d.Id).ToHashSet();
        return data.Assignments
            .Where(a => a.IsCurrent && determinationIds.Contains(a.DeterminationId))
            .Select(a => a.ResultId)
            .ToList();
    }

    /// <summary>
    /// Un resultado se puede borrar si es viejo, está resuelto, su protocolo también se borra (o no tiene) y nadie lo
    /// tocó después del límite.
    /// </summary>
    private static HashSet<long> CandidateResults(Snapshot data, DateTimeOffset cutoff, HashSet<long> protectedResults, HashSet<long> protocols)
    {
        HashSet<long> survivingDeterminations = data.Determinations.Where(d => !protocols.Contains(d.ProtocolId)).Select(d => d.Id).ToHashSet();
        var chosenBySurvivor = data.Determinations
            .Where(d => survivingDeterminations.Contains(d.Id) && d.ChosenResultId is not null)
            .Select(d => d.ChosenResultId!.Value)
            .ToHashSet();

        var candidates = new HashSet<long>();
        foreach (ResultRow result in data.Results)
        {
            List<AssignmentRow> assignments = data.Assignments.Where(a => a.ResultId == result.Id).ToList();
            bool isOld = result.ReceivedAt < cutoff
                && assignments.All(a => a.CreatedAt < cutoff)
                && (!data.LastVersionByResult.TryGetValue(result.Id, out DateTimeOffset lastVersion) || lastVersion < cutoff);
            bool staysWithSurvivor = assignments.Any(a => a.IsCurrent && survivingDeterminations.Contains(a.DeterminationId))
                || chosenBySurvivor.Contains(result.Id);

            if (isOld && !protectedResults.Contains(result.Id) && !staysWithSurvivor)
            {
                candidates.Add(result.Id);
            }
        }

        return candidates;
    }

    /// <summary>
    /// Al arrancar, la ingesta vuelve a cargar lo que esté en el diario y no en la base (doc 02 §4). Por eso un mensaje
    /// se borra solo si se borra todo su archivo del diario (uno por día): todos sus mensajes son anteriores al límite
    /// y se pueden borrar.
    /// </summary>
    private static HashSet<long> MessagesOfWholeJournalFiles(Snapshot data, DateTimeOffset cutoff, HashSet<long> candidateResults)
    {
        var openMessages = data.Cases.Where(c => c.IsOpen && c.MessageId is not null).Select(c => c.MessageId!.Value).ToHashSet();
        var purgeable = new HashSet<long>();

        foreach (IGrouping<string, MessageRow> file in data.Messages.GroupBy(m => m.JournalFile))
        {
            bool allCanGo = file.All(m =>
                m.ReceivedAt < cutoff
                && !openMessages.Contains(m.Id)
                && data.Results.Where(r => r.MessageId == m.Id).All(r => candidateResults.Contains(r.Id)));

            if (allCanGo)
            {
                purgeable.UnionWith(file.Select(m => m.Id));
            }
        }

        return purgeable;
    }

    /// <summary>Una muestra se borra cuando ya no le queda ningún resultado y no tiene un caso abierto.</summary>
    private static HashSet<long> PurgeableSamples(Snapshot data, DateTimeOffset cutoff, HashSet<long> results)
    {
        var withOpenCase = data.Cases.Where(c => c.IsOpen && c.SampleId is not null).Select(c => c.SampleId!.Value).ToHashSet();
        return data.Samples
            .Where(s => s.CreatedAt < cutoff
                && !withOpenCase.Contains(s.Id)
                && data.SampleLinks.Where(l => l.DeviceSampleId == s.Id).All(l => results.Contains(l.ReceivedResultId)))
            .Select(s => s.Id)
            .ToHashSet();
    }

    /// <summary>Un PDF viejo se borra si no es de un protocolo que queda.</summary>
    private static HashSet<long> PurgeablePdfs(Snapshot data, HashSet<long> oldPdfs, HashSet<long> protocols)
    {
        var ofSurvivingProtocol = data.ProtocolDocuments
            .Where(d => !protocols.Contains(d.ProtocolId))
            .Select(d => d.PdfDocumentId)
            .ToHashSet();
        return oldPdfs.Where(id => !ofSurvivingProtocol.Contains(id)).ToHashSet();
    }

    /// <summary>Una conexión cerrada se borra cuando ya no le queda ningún mensaje.</summary>
    private static List<Guid> PurgeableConnections(Snapshot data, DateTimeOffset cutoff, HashSet<long> messages)
    {
        var withMessages = data.Messages.Where(m => !messages.Contains(m.Id)).Select(m => m.ConnectionId).ToHashSet();
        return data.Connections
            .Where(c => c.ClosedAt is not null && c.ClosedAt < cutoff && !withMessages.Contains(c.Id))
            .Select(c => c.Id)
            .ToList();
    }

    /// <summary>
    /// Los casos cerrados que nombran algo que se borra se van con eso. Un caso abierto nunca nombra algo que se borra:
    /// lo que tiene un caso abierto se conserva.
    /// </summary>
    private static List<long> ClosedCasesAbout(
        Snapshot data, HashSet<long> protocols, HashSet<long> determinations, HashSet<long> results, HashSet<long> samples, HashSet<long> messages, HashSet<long> pdfs)
    {
        return data.Cases
            .Where(c => !c.IsOpen && (
                (c.ProtocolId is long protocolId && protocols.Contains(protocolId))
                || (c.DeterminationId is long determinationId && determinations.Contains(determinationId))
                || (c.ResultId is long resultId && results.Contains(resultId))
                || (c.SampleId is long sampleId && samples.Contains(sampleId))
                || (c.MessageId is long messageId && messages.Contains(messageId))
                || (c.PdfId is long pdfId && pdfs.Contains(pdfId))))
            .Select(c => c.Id)
            .ToList();
    }
}
