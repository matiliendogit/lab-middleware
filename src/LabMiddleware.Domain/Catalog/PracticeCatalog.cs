namespace LabMiddleware.Domain.Catalog;

/// <summary>Una práctica del LIS en el catálogo (doc 05 §5). <paramref name="Items"/> solo en los paneles, en su orden.</summary>
public sealed record CatalogPractice(string Code, string Name, PracticeKind Kind, IReadOnlyList<string> Items);

/// <summary>
/// El catálogo de prácticas del LIS: qué es cada código del PDF (simple, panel o administrativa) y, si es un panel,
/// qué determinaciones genera. Los paneles se expanden por catálogo, no por lo impreso (doc 05 §5).
/// </summary>
public sealed class PracticeCatalog
{
    private readonly Dictionary<string, CatalogPractice> _practicesByCode;

    public PracticeCatalog(IEnumerable<CatalogPractice> practices)
    {
        // Código como texto exacto: 05 y 001 tienen ceros a la izquierda (regla 8 de CLAUDE.md).
        _practicesByCode = new Dictionary<string, CatalogPractice>(StringComparer.Ordinal);
        foreach (CatalogPractice practice in practices)
        {
            _practicesByCode.Add(practice.Code, practice);
        }
    }

    /// <summary>La práctica con ese código, o null si no está en el catálogo.</summary>
    public CatalogPractice? Find(string code)
    {
        return _practicesByCode.GetValueOrDefault(code);
    }
}
