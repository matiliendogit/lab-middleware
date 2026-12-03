using LabMiddleware.Domain.Catalog;
using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Domain.Cross;

/// <summary>
/// La regla del cruce para un resultado (doc 06 §3): asigna solo cuando la coincidencia es exacta y única (D30);
/// en cualquier otro caso espera o abre un caso con una propuesta. Es pura: no lee ni escribe la base.
/// </summary>
public static class CrossRules
{
    public const string ExactUniqueRule = "ExactUnique";

    /// <summary>La asignación la hizo el operador (doc 06 §4).</summary>
    public const string ManualRule = "Manual";

    /// <param name="protocols">Los protocolos existentes cuyo número aparece en el PID-5 (pueden faltar algunos o todos).</param>
    /// <param name="awaitingTimeout">Cuánto se espera el protocolo antes de pasar a "sin asignar" (decisión de MATI: 2 h).</param>
    public static CrossDecision Evaluate(
        ResultToCross result,
        TestCatalog tests,
        IReadOnlyList<CandidateProtocol> protocols,
        DateTimeOffset now,
        TimeSpan awaitingTimeout)
    {
        // 1. Un resultado con problemas no se asigna solo (doc 06 §6.3).
        if (result.HasParseIssues)
        {
            return Case(ReviewCaseType.ResultWithParseIssues, "El valor no se pudo leer como número.", CaseProposal.None);
        }

        // 2. Retransmisión probable: no cuenta como repetición de la prueba (doc 04 §4.4).
        if (result.IsRetransmission)
        {
            return Case(ReviewCaseType.RetransmissionProbable, "Los mismos bytes que otro mensaje del mismo día.", CaseProposal.None);
        }

        // 3. El código tiene que estar en el mapeo, por texto exacto (R27; regla 8).
        TestResolution resolution = tests.Resolve(result.TestCode);
        if (resolution.Test is null)
        {
            var proposal = new CaseProposal([], SimilarTestCode: resolution.SimilarTestCode);
            return Case(ReviewCaseType.UnknownTestCode, $"El código de prueba {result.TestCode} no está en el mapeo.", proposal);
        }

        // 4. Sin protocolo todavía: se espera; pasado el tiempo, sin asignar.
        IReadOnlyList<string> numbers = result.Identification.Protocols;
        if (protocols.Count == 0)
        {
            return AwaitOrGiveUp(result, numbers, now, awaitingTimeout);
        }

        // 5. Varios protocolos en el PID-5 (D26): nunca se asigna solo; se propone.
        if (numbers.Count > 1)
        {
            return ProposeAmongSeveralProtocols(resolution.Test, protocols);
        }

        CandidateProtocol protocol = protocols[0];

        // 6. El apellido tipeado no coincide con el paciente del PDF (D24; doc 06 §2.5): no se asigna solo.
        if (PatientNameMatcher.Contradicts(result.Identification.ExtraText, protocol.PatientName))
        {
            string reason = $"El texto \"{result.Identification.ExtraText}\" no coincide con el paciente del protocolo {protocol.Number}.";
            return Case(ReviewCaseType.SurnameMismatch, reason, new CaseProposal([protocol.Number], protocol.Number));
        }

        // 7. Variante desactivada (D22): se guarda y no se asigna sola.
        if (!resolution.Test.IsActive)
        {
            string reason = $"La variante {resolution.Test.Variant} de {resolution.Test.TestName} está desactivada.";
            return Case(ReviewCaseType.InactiveVariant, reason, new CaseProposal([protocol.Number], protocol.Number));
        }

        // 8. La determinación tiene que estar pedida, sola o dentro de un panel.
        CandidateDetermination? determination = FindDetermination(protocol, resolution.Test);
        if (determination is null)
        {
            string reason = $"El protocolo {protocol.Number} no pide {resolution.Test.TestName}.";
            return Case(ReviewCaseType.TestNotRequested, reason, new CaseProposal([protocol.Number]));
        }

        return AssignTo(determination, result, resolution.Test, tests, ExactUniqueRule);
    }

    /// <summary>
    /// El operador asigna el resultado a un protocolo (doc 06 §4). Decide él: no se miran el apellido, la variante
    /// inactiva, la retransmisión ni el valor. Pero la determinación sale siempre del mapeo, por código exacto
    /// (regla 8), así que se rechaza un código sin mapeo o una prueba que el protocolo no pide. Los duplicados, las
    /// diluciones y los criterios de las calculadas se tratan igual que en el cruce automático.
    /// </summary>
    /// <returns>La asignación, o un <see cref="OpenResultCase"/> con el motivo por el que no se puede.</returns>
    public static CrossDecision EvaluateManual(ResultToCross result, TestCatalog tests, CandidateProtocol protocol)
    {
        TestResolution resolution = tests.Resolve(result.TestCode);
        if (resolution.Test is null)
        {
            var proposal = new CaseProposal([protocol.Number], protocol.Number, resolution.SimilarTestCode);
            return Case(ReviewCaseType.UnknownTestCode, $"El código de prueba {result.TestCode} no está en el mapeo.", proposal);
        }

        CandidateDetermination? determination = FindDetermination(protocol, resolution.Test);
        if (determination is null)
        {
            string reason = $"El protocolo {protocol.Number} no pide {resolution.Test.TestName}.";
            return Case(ReviewCaseType.TestNotRequested, reason, new CaseProposal([protocol.Number], protocol.Number));
        }

        return AssignTo(determination, result, resolution.Test, tests, ManualRule);
    }

    private static CrossDecision AwaitOrGiveUp(ResultToCross result, IReadOnlyList<string> numbers, DateTimeOffset now, TimeSpan awaitingTimeout)
    {
        bool waitedLongEnough = now - result.ReceivedAt >= awaitingTimeout;
        if (!waitedLongEnough)
        {
            return new AwaitProtocol();
        }

        string reason = $"No apareció el protocolo {string.Join(" ni ", numbers)}.";
        return Case(ReviewCaseType.ProtocolNotFound, reason, new CaseProposal(numbers));
    }

    /// <summary>D26: se proponen los protocolos que piden la determinación; si es uno solo, va preseleccionado.</summary>
    private static CrossDecision ProposeAmongSeveralProtocols(MappedTest test, IReadOnlyList<CandidateProtocol> protocols)
    {
        var requesting = new List<string>();
        foreach (CandidateProtocol protocol in protocols)
        {
            if (FindDetermination(protocol, test) is not null)
            {
                requesting.Add(protocol.Number);
            }
        }

        string? preselected = requesting.Count == 1 ? requesting[0] : null;
        string reason = $"El PID-5 trae varios protocolos; {requesting.Count} piden {test.TestName}.";
        return Case(ReviewCaseType.SeveralProtocols, reason, new CaseProposal(requesting, preselected));
    }

    /// <summary>
    /// Asigna. Si la determinación ya tenía resultados, es un duplicado (R18): se conservan todos y el operador elige.
    /// Si el resultado viene de una dilución manual, el factor se confirma (D25).
    /// </summary>
    private static AssignResult AssignTo(CandidateDetermination determination, ResultToCross result, MappedTest test, TestCatalog tests, string rule)
    {
        bool isManualDilution = result.Identification.DilutionText is not null;

        if (determination.AssignedResults.Count > 0)
        {
            var allResults = new List<AssignedResult>(determination.AssignedResults) { new(result.ResultId, isManualDilution, result.TestCode) };
            var proposal = new CaseProposal([], ResultIds: ResultIdsOf(allResults), PreselectedResultId: PreselectFromDuplicates(allResults, tests));
            var duplicate = new DeterminationCase(ReviewCaseType.Duplicate, "La determinación tiene más de un resultado.", proposal);
            return new AssignResult(determination.Id, rule, DeterminationState.InReview, duplicate);
        }

        if (isManualDilution)
        {
            var proposal = new CaseProposal([], ResultIds: [result.ResultId], PreselectedResultId: result.ResultId);
            string reason = $"Dilución {result.Identification.DilutionText}: confirmar el factor ×{result.Identification.ProposedDilutionFactor}.";
            var dilution = new DeterminationCase(ReviewCaseType.DilutionToConfirm, reason, proposal);
            return new AssignResult(determination.Id, rule, DeterminationState.InReview, dilution);
        }

        // D23: una calculada por el equipo se usa, pero si no cumple el criterio del laboratorio queda en revisión.
        DeterminationCase? calculatedCase = CalculatedTestRules.Check(test, result, tests);
        if (calculatedCase is not null)
        {
            return new AssignResult(determination.Id, rule, DeterminationState.InReview, calculatedCase);
        }

        return new AssignResult(determination.Id, rule, DeterminationState.Received, Case: null);
    }

    /// <summary>
    /// D25 y D33: si entre los resultados hay una sola dilución manual, se propone esa. Si no, y hay una sola medida
    /// entre calculadas (la LDL directa contra la calculada, doc 06 §6bis), se propone la medida. Si no, ninguno:
    /// puede ser una dilución automática del equipo y no se adivina.
    /// </summary>
    private static long? PreselectFromDuplicates(List<AssignedResult> results, TestCatalog tests)
    {
        long? dilutedChoice = SingleManualDilution(results);
        if (dilutedChoice is not null)
        {
            return dilutedChoice;
        }

        return SingleMeasuredAmongCalculated(results, tests);
    }

    private static long? SingleManualDilution(List<AssignedResult> results)
    {
        long? diluted = null;
        int dilutedCount = 0;
        foreach (AssignedResult assigned in results)
        {
            if (assigned.IsManualDilution)
            {
                diluted = assigned.ResultId;
                dilutedCount++;
            }
        }

        return dilutedCount == 1 ? diluted : null;
    }

    private static long? SingleMeasuredAmongCalculated(List<AssignedResult> results, TestCatalog tests)
    {
        long? measured = null;
        int measuredCount = 0;
        int calculatedCount = 0;
        foreach (AssignedResult assigned in results)
        {
            TestKind? kind = tests.Resolve(assigned.TestCode).Test?.Kind;
            if (kind == TestKind.Measured)
            {
                measured = assigned.ResultId;
                measuredCount++;
            }
            else if (kind == TestKind.CalculatedByDevice)
            {
                calculatedCount++;
            }
        }

        return measuredCount == 1 && calculatedCount > 0 ? measured : null;
    }

    private static List<long> ResultIdsOf(List<AssignedResult> results)
    {
        var ids = new List<long>();
        foreach (AssignedResult assigned in results)
        {
            ids.Add(assigned.ResultId);
        }

        return ids;
    }

    /// <summary>La determinación del protocolo que produce esa prueba, si está pedida y la hace este equipo.</summary>
    private static CandidateDetermination? FindDetermination(CandidateProtocol protocol, MappedTest test)
    {
        foreach (CandidateDetermination determination in protocol.Determinations)
        {
            bool samePractice = determination.PracticeCode == test.Determination.PracticeCode;
            bool sameItem = determination.PanelItem == test.Determination.PanelItem;
            bool isForThisDevice = determination.State != DeterminationState.NotDoneByThisDevice
                && determination.State != DeterminationState.UnknownPractice;

            if (samePractice && sameItem && isForThisDevice)
            {
                return determination;
            }
        }

        return null;
    }

    private static OpenResultCase Case(ReviewCaseType type, string reason, CaseProposal proposal)
    {
        return new OpenResultCase(type, reason, proposal);
    }
}
