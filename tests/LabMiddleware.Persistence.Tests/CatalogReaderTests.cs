using LabMiddleware.Domain.Catalog;
using LabMiddleware.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace LabMiddleware.Persistence.Tests;

/// <summary>
/// El catálogo y el mapeo que cargó la migración AddTestCatalog, leídos con el rol del servicio (H6, H8a).
/// </summary>
[TestFixture]
[Category(TestDatabase.Category)]
public class CatalogReaderTests
{
    private const string DeviceName = "BS-200E";

    [Test]
    public async Task Load_ReturnsTheSameTestsAsTheSeed()
    {
        CatalogSeedData seed = CatalogSeed.Load();

        TestCatalog catalog = (await NewReader().LoadAsync(DeviceName, CancellationToken.None)).Tests;

        Assert.That(catalog.Tests, Has.Count.EqualTo(seed.Tests.Count));
        foreach (SeedTest expected in seed.Tests)
        {
            MappedTest? actual = catalog.Resolve(expected.Code).Test;
            Assert.That(actual, Is.Not.Null, $"Falta el código {expected.Code}.");
            Assert.That(
                (actual!.Determination.PracticeCode, actual.Determination.PanelItem, actual.Variant, actual.Kind, actual.IsVerified, actual.IsActive),
                Is.EqualTo((expected.Practice, expected.Item, expected.Variant, expected.Kind, expected.Verified, true)),
                $"El código {expected.Code} no coincide con la semilla.");
        }
    }

    [Test]
    public async Task Load_ThenResolve_GoesFromTheDeviceCodeToItsDetermination()
    {
        TestCatalog catalog = (await NewReader().LoadAsync(DeviceName, CancellationToken.None)).Tests;

        MappedTest? test = catalog.Resolve("1922").Test;

        Assert.That(test?.Determination, Is.EqualTo(new Determination("192", "CREATININA", PanelItem: null)));
        Assert.That(test?.Variant, Is.EqualTo("wiener"));
    }

    [Test]
    public async Task Migration_LoadsEveryPracticeAndPanelItemOfTheSeed()
    {
        CatalogSeedData seed = CatalogSeed.Load();
        int expectedItems = seed.Practices.Sum(practice => practice.Items?.Count ?? 0);

        await using LabDbContext db = TestDatabase.CreateContext(DatabaseSetUp.Connections.App);
        int practices = await db.LisPractices.CountAsync();
        int items = await db.LisPracticeItems.CountAsync();

        Assert.That(practices, Is.EqualTo(seed.Practices.Count));
        Assert.That(items, Is.EqualTo(expectedItems));
    }

    [Test]
    public async Task Load_PracticeCatalog_HasTheHepatogramWithItsItemsInOrder()
    {
        PracticeCatalog practices = (await NewReader().LoadAsync(DeviceName, CancellationToken.None)).Practices;

        CatalogPractice? hepatogram = practices.Find("481");

        Assert.That(hepatogram?.Kind, Is.EqualTo(PracticeKind.Panel));
        Assert.That(hepatogram?.Items, Is.EqualTo(new[] { "GOT", "GPT", "FAL", "BT", "BD", "BI" }));
    }

    /// <summary>Con el rol del servicio, como lo usará el cruce (H8).</summary>
    private static CatalogReader NewReader()
    {
        var factory = new PooledDbContextFactory<LabDbContext>(LabDbContextOptions.Create(DatabaseSetUp.Connections.App));
        return new CatalogReader(factory);
    }
}
