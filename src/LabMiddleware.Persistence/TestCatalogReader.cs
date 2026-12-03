using LabMiddleware.Domain.Catalog;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>
/// Lee el mapeo de pruebas de un equipo, con la determinación de cada prueba, y lo devuelve como un
/// <see cref="TestCatalog"/> del dominio. Lo usará el cruce (H8). Son pocas filas: se leen todas juntas.
/// </summary>
public sealed class TestCatalogReader(IDbContextFactory<LabDbContext> contextFactory)
{
    public async Task<TestCatalog> LoadAsync(string deviceName, CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        int deviceId = await db.GetDeviceIdAsync(deviceName, cancellationToken);

        List<TestMapping> mappings = await db.TestMappings
            .Where(m => m.DeviceId == deviceId)
            .ToListAsync(cancellationToken);
        Dictionary<string, LisPractice> practicesByCode = await db.LisPractices
            .ToDictionaryAsync(p => p.Code, StringComparer.Ordinal, cancellationToken);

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
