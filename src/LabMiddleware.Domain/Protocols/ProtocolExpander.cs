using LabMiddleware.Domain.Catalog;

namespace LabMiddleware.Domain.Protocols;

/// <summary>Una práctica pedida, como figura en el protocolo.</summary>
public sealed record RequestedPractice(string Code, string Name);

/// <summary>Una determinación del protocolo virtual, en el orden de la hoja (doc 07 §3.3).</summary>
/// <param name="PanelItem">Ítem del panel (GOT); null en una práctica simple o en un panel sin ítems conocidos.</param>
public sealed record ExpandedDetermination(
    string PracticeCode,
    string PracticeName,
    string? PanelItem,
    int Order,
    DeterminationState State);

/// <summary>
/// Convierte las prácticas pedidas en determinaciones (doc 05 §5): cada simple es una, cada panel se expande en los
/// ítems del catálogo y las administrativas no generan ninguna. Lo hace el núcleo, no el lector de PDF (doc 05 §9).
/// </summary>
public static class ProtocolExpander
{
    /// <summary>Los códigos pedidos que no están en el catálogo: se guardan igual y abren un caso (doc 05 §6).</summary>
    public static List<string> UnknownPracticeCodes(IReadOnlyList<ExpandedDetermination> determinations)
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

    public static List<ExpandedDetermination> Expand(
        IReadOnlyList<RequestedPractice> practices, PracticeCatalog practiceCatalog, TestCatalog testCatalog)
    {
        var determinations = new List<ExpandedDetermination>();

        foreach (RequestedPractice requested in practices)
        {
            CatalogPractice? practice = practiceCatalog.Find(requested.Code);
            if (practice is null)
            {
                // Doc 05 §6: un código que no está en el catálogo no se descarta. Va con su texto y un aviso.
                Add(determinations, requested, panelItem: null, DeterminationState.UnknownPractice);
                continue;
            }

            switch (practice.Kind)
            {
                case PracticeKind.Administrative:
                    // Acto bioquímico: no es una determinación y no va a la hoja (doc 05 §2.3).
                    break;
                case PracticeKind.Panel when practice.Items.Count > 0:
                    foreach (string item in practice.Items)
                    {
                        Add(determinations, requested, item, StateFor(requested.Code, item, testCatalog));
                    }

                    break;
                default:
                    // Una simple, o un panel sin ítems conocidos (hemograma): una sola determinación.
                    Add(determinations, requested, panelItem: null, StateFor(requested.Code, null, testCatalog));
                    break;
            }
        }

        return determinations;
    }

    private static DeterminationState StateFor(string practiceCode, string? panelItem, TestCatalog testCatalog)
    {
        bool thisDeviceDoesIt = testCatalog.HasTestFor(practiceCode, panelItem);
        return thisDeviceDoesIt ? DeterminationState.Pending : DeterminationState.NotDoneByThisDevice;
    }

    private static void Add(List<ExpandedDetermination> determinations, RequestedPractice requested, string? panelItem, DeterminationState state)
    {
        int order = determinations.Count + 1;
        determinations.Add(new ExpandedDetermination(requested.Code, requested.Name, panelItem, order, state));
    }
}
