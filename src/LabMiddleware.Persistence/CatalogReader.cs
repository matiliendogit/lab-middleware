using LabMiddleware.Application.Cross;
using LabMiddleware.Domain.Catalog;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>
/// Lee el catálogo de prácticas y el mapeo de pruebas de un equipo, y los devuelve como objetos del dominio.
/// Los usa el cruce (H8). Son pocas filas: se leen todas juntas.
/// </summary>
public sealed class CatalogReader(IDbContextFactory<LabDbContext> contextFactory)
{
    public async Task<Catalogs> LoadAsync(string deviceName, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        int deviceId = await db.GetDeviceIdAsync(deviceName, cancellationToken);

        List<LisPractice> practices = await db.LisPractices.ToListAsync(cancellationToken);
        List<LisPracticeItem> items = await db.LisPracticeItems.OrderBy(i => i.ItemOrder).ToListAsync(cancellationToken);
        List<TestMapping> mappings = await db.TestMappings.Where(m => m.DeviceId == deviceId).ToListAsync(cancellationToken);

        return new Catalogs(ToPracticeCatalog(practices, items), ToTestCatalog(mappings, practices));
    }

    private static PracticeCatalog ToPracticeCatalog(List<LisPractice> practices, List<LisPracticeItem> items)
    {
        var catalogPractices = new List<CatalogPractice>();
        foreach (LisPractice practice in practices)
        {
            List<string> practiceItems = items
                .Where(item => item.PracticeCode == practice.Code)
                .Select(item => item.Name)
                .ToList();
            catalogPractices.Add(new CatalogPractice(practice.Code, practice.Name, practice.Kind, practiceItems));
        }

        return new PracticeCatalog(catalogPractices);
    }

    private static TestCatalog ToTestCatalog(List<TestMapping> mappings, List<LisPractice> practices)
    {
        Dictionary<string, LisPractice> practicesByCode = practices.ToDictionary(p => p.Code, StringComparer.Ordinal);

        var tests = new List<MappedTest>();
        foreach (TestMapping mapping in mappings)
        {
            LisPractice practice = practicesByCode[mapping.PracticeCode];
            var determination = new Determination(practice.Code, practice.Name, mapping.PanelItem);

            tests.Add(new MappedTest(
                mapping.TestCode,
                mapping.TestName,
                mapping.Variant,
                mapping.Kind,
                determination,
                mapping.IsVerified,
                mapping.IsActive));
        }

        return new TestCatalog(tests);
    }
}
