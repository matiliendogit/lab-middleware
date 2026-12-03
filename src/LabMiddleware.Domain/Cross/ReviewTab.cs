namespace LabMiddleware.Domain.Cross;

/// <summary>En qué pestaña de la bandeja va un caso abierto (doc 07 §2.3).</summary>
public enum ReviewTab
{
    /// <summary>Resultados sin protocolo claro: piden que el operador los asigne.</summary>
    Unassigned,

    /// <summary>Lo demás: identificación, grupo, duplicados, diluciones, calculadas, PDF y mensajes.</summary>
    Review,
}

public static class ReviewTabs
{
    private static readonly ReviewCaseType[] UnassignedTypes =
    [
        ReviewCaseType.ProtocolNotFound,
        ReviewCaseType.TestNotRequested,
        ReviewCaseType.UnknownTestCode,
        ReviewCaseType.InactiveVariant,
        ReviewCaseType.UnassignedByOperator,
    ];

    public static ReviewTab Of(ReviewCaseType type)
    {
        return UnassignedTypes.Contains(type) ? ReviewTab.Unassigned : ReviewTab.Review;
    }
}
