using LabMiddleware.Domain.Catalog;

namespace LabMiddleware.Domain.Cross;

/// <summary>Un protocolo sugerido y por qué, para que el operador no confíe a ciegas (doc 06 §4).</summary>
public sealed record ProtocolSuggestion(string Number, IReadOnlyList<string> Reasons);

/// <summary>
/// Arma las sugerencias de un resultado cuyo protocolo no apareció (doc 06 §4). Sin pesos numéricos: primero el que
/// coincide en apellido, después el que pide la prueba y todavía no tiene resultado, y el resto. Nunca se aplican solas.
/// </summary>
public static class ProtocolSuggestions
{
    public const string SimilarNumberReason = "número parecido";
    public const string SurnameMatchesReason = "el apellido coincide";
    public const string RequestsTheTestReason = "pide la prueba y no tiene resultado";

    /// <param name="similarProtocols">Los protocolos con número parecido a alguno de los tipeados.</param>
    public static List<ProtocolSuggestion> Build(ResultToCross result, MappedTest? test, IReadOnlyList<CandidateProtocol> similarProtocols)
    {
        var ranked = new List<(ProtocolSuggestion Suggestion, bool SurnameMatches, bool RequestsTheTest)>();

        foreach (CandidateProtocol protocol in similarProtocols)
        {
            var reasons = new List<string> { SimilarNumberReason };

            bool surnameMatches = PatientNameMatcher.Confirms(result.Identification.ExtraText, protocol.PatientName);
            if (surnameMatches)
            {
                reasons.Add(SurnameMatchesReason);
            }

            bool requestsTheTest = test is not null && RequestsWithoutResult(protocol, test);
            if (requestsTheTest)
            {
                reasons.Add(RequestsTheTestReason);
            }

            ranked.Add((new ProtocolSuggestion(protocol.Number, reasons), surnameMatches, requestsTheTest));
        }

        ranked.Sort(CompareByStrength);

        var suggestions = new List<ProtocolSuggestion>();
        foreach (var item in ranked)
        {
            suggestions.Add(item.Suggestion);
        }

        return suggestions;
    }

    private static int CompareByStrength(
        (ProtocolSuggestion Suggestion, bool SurnameMatches, bool RequestsTheTest) first,
        (ProtocolSuggestion Suggestion, bool SurnameMatches, bool RequestsTheTest) second)
    {
        if (first.SurnameMatches != second.SurnameMatches)
        {
            return first.SurnameMatches ? -1 : 1;
        }

        if (first.RequestsTheTest != second.RequestsTheTest)
        {
            return first.RequestsTheTest ? -1 : 1;
        }

        return string.CompareOrdinal(first.Suggestion.Number, second.Suggestion.Number);
    }

    private static bool RequestsWithoutResult(CandidateProtocol protocol, MappedTest test)
    {
        foreach (CandidateDetermination determination in protocol.Determinations)
        {
            bool isTheTest = determination.PracticeCode == test.Determination.PracticeCode
                && determination.PanelItem == test.Determination.PanelItem;
            if (isTheTest && determination.AssignedResults.Count == 0)
            {
                return true;
            }
        }

        return false;
    }
}
