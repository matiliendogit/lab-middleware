using LabMiddleware.Domain.Catalog;
using LabMiddleware.Persistence.Seed;

// Fuera de LabMiddleware.Persistence.Tests a propósito: así no depende de la base de prueba y corre en cualquier PC.
namespace LabMiddleware.Persistence.SeedTests;

/// <summary>
/// La semilla del catálogo contra el doc 09 §1, fila por fila (doc 11, H6: cada código resuelve a su determinación
/// o a "sin verificar"). Si alguien cambia el JSON, estas pruebas dicen qué fila dejó de coincidir con el documento.
/// </summary>
[TestFixture]
public class CatalogSeedTests
{
    private const int Doc09TestCount = 46;
    private const int VerifiedTestCount = 21;

    private static readonly CatalogSeedData Seed = CatalogSeed.Load();

    // Doc 09 §1: código del equipo, práctica del LIS, ítem del panel, variante, verificado.
    [TestCase("412", "412", null, "biotecnica", true)]
    [TestCase("902", "902", null, "biotecnica", true)]
    [TestCase("192", "192", null, "biotecnica", true)]
    [TestCase("904", "905", null, "biotecnica", false)]
    [TestCase("763", "763", null, "biotecnica", false)]
    [TestCase("015", "015", null, "biotecnica", false)]
    [TestCase("873", "481", "GOT", "biotecnica", true)]
    [TestCase("874", "481", "GPT", "biotecnica", true)]
    [TestCase("420", "420", null, "biotecnica", true)]
    [TestCase("357", "481", "FAL", "biotecnica", true)]
    [TestCase("190", "190", null, "biotecnica", false)]
    [TestCase("594", "594", null, "biotecnica", false)]
    [TestCase("022", "022", null, "biotecnica", false)]
    [TestCase("174", "174", null, "biotecnica", true)]
    [TestCase("876", "876", null, "biotecnica", true)]
    [TestCase("133", "133", null, "biotecnica", false)]
    [TestCase("362", "362", null, "biotecnica", false)]
    [TestCase("761", "761", null, "biotecnica", false)]
    [TestCase("653", "653", null, "biotecnica", false)]
    [TestCase("1035", "1035", null, "biotecnica", false)]
    [TestCase("1040", "1040", null, "biotecnica", false)]
    [TestCase("343", "343", null, "biotecnica", false)]
    [TestCase("1102", "481", "BD", "biotecnica", true)]
    [TestCase("1101", "481", "BT", "biotecnica", true)]
    [TestCase("592", "592", null, "biotecnica", true)]
    [TestCase("767", "767", null, "biotecnica", false)]
    [TestCase("1106", "481", "BT", "wiener", true)]
    [TestCase("1105", "481", "BD", "wiener", true)]
    [TestCase("3571", "481", "FAL", "wiener", true)]
    [TestCase("7611", "761", null, "gt_lab", false)]
    [TestCase("9021", "902", null, "wiener", true)]
    [TestCase("4121", "412", null, "wiener", true)]
    [TestCase("8761", "876", null, "wiener", true)]
    [TestCase("10401", "1040", null, "wiener", false)]
    [TestCase("1922", "192", null, "wiener", true)]
    [TestCase("1931", "1931", null, null, false)]
    [TestCase("1921", "1921", null, null, false)]
    [TestCase("193", "193", null, null, false)]
    [TestCase("7671", "7671", null, null, false)]
    [TestCase("1923", "1923", null, null, false)]
    [TestCase("10402", "1040", null, null, false)]
    [TestCase("1103", "481", "BI", "biotecnica", true)]
    [TestCase("134", "134", null, null, false)]
    [TestCase("1331", "1331", null, null, false)]
    [TestCase("1104", "481", "BI", "wiener", true)]
    [TestCase("3910", "3910", null, null, false)]
    public void Seed_TestOfDoc09_GoesToItsDetermination(string code, string practice, string? item, string? variant, bool verified)
    {
        TestResolution resolution = SeedAsCatalog().Resolve(code);

        Assert.That(resolution.IsMapped, Is.True, $"El código {code} no está en la semilla.");
        MappedTest test = resolution.Test!;
        Assert.Multiple(() =>
        {
            Assert.That(test.Determination.PracticeCode, Is.EqualTo(practice));
            Assert.That(test.Determination.PanelItem, Is.EqualTo(item));
            Assert.That(test.Variant, Is.EqualTo(variant));
            Assert.That(test.IsVerified, Is.EqualTo(verified));
        });
    }

    [TestCase("1931", TestKind.TypedInDevice)]
    [TestCase("193", TestKind.CalculatedByDevice)]
    [TestCase("7671", TestKind.Unknown)]
    [TestCase("1923", TestKind.Measured)]
    [TestCase("10402", TestKind.CalculatedByDevice)]
    [TestCase("1040", TestKind.Measured)]
    [TestCase("1103", TestKind.CalculatedByDevice)]
    public void Seed_TestKind_IsTheOneOfDoc09(string code, TestKind expectedKind)
    {
        // Prot 24 hs: el doc 09 dice "no se sabe", así que queda Unknown y no se adivina.
        TestResolution resolution = SeedAsCatalog().Resolve(code);

        Assert.That(resolution.Test?.Kind, Is.EqualTo(expectedKind));
    }

    [Test]
    public void Seed_HasTheFortySixTestsOfDoc09()
    {
        Assert.That(Seed.Tests, Has.Count.EqualTo(Doc09TestCount));
    }

    [Test]
    public void Seed_TwentyOneTestsAreVerified()
    {
        int verified = Seed.Tests.Count(test => test.Verified);

        Assert.That(verified, Is.EqualTo(VerifiedTestCount));
    }

    [Test]
    public void Seed_CodesWithLeadingZero_KeepIt()
    {
        // Regla 8 de CLAUDE.md: 015 no es 15.
        string[] codes = Seed.Tests.Select(test => test.Code).ToArray();

        Assert.That(codes, Does.Contain("015").And.Contain("022"));
        Assert.That(codes, Does.Not.Contain("15").And.Not.Contain("22"));
    }

    [Test]
    public void Seed_Hepatogram_HasItsSixItemsInOrder()
    {
        SeedPractice hepatogram = Seed.Practices.Single(practice => practice.Code == "481");

        Assert.That(hepatogram.Kind, Is.EqualTo(PracticeKind.Panel));
        Assert.That(hepatogram.Items, Is.EqualTo(new[] { "GOT", "GPT", "FAL", "BT", "BD", "BI" }));
    }

    [TestCase("001")]
    [TestCase("1001")]
    public void Seed_ActoBioquimico_IsAdministrative(string code)
    {
        SeedPractice practice = Seed.Practices.Single(p => p.Code == code);

        Assert.That(practice.Kind, Is.EqualTo(PracticeKind.Administrative));
    }

    [Test]
    public void FindErrors_TheRealSeed_HasNone()
    {
        Assert.That(CatalogSeed.FindErrors(Seed), Is.Empty);
    }

    [Test]
    public void FindErrors_RepeatedTestCode_IsReported()
    {
        CatalogSeedData broken = Seed with { Tests = [.. Seed.Tests, Seed.Tests[0]] };

        Assert.That(CatalogSeed.FindErrors(broken), Has.One.Contains("repetida"));
    }

    [Test]
    public void FindErrors_TestToAPracticeThatDoesNotExist_IsReported()
    {
        SeedTest test = Seed.Tests[0] with { Code = "99999", Practice = "99999" };
        CatalogSeedData broken = Seed with { Tests = [.. Seed.Tests, test] };

        Assert.That(CatalogSeed.FindErrors(broken), Has.One.Contains("no está en el catálogo"));
    }

    [Test]
    public void FindErrors_TestToAPanelItemThatDoesNotExist_IsReported()
    {
        SeedTest test = Seed.Tests[0] with { Code = "99999", Practice = "481", Item = "XYZ" };
        CatalogSeedData broken = Seed with { Tests = [.. Seed.Tests, test] };

        Assert.That(CatalogSeed.FindErrors(broken), Has.One.Contains("ítem que no existe"));
    }

    [Test]
    public void FindErrors_TestToAnAdministrativePractice_IsReported()
    {
        SeedTest test = Seed.Tests[0] with { Code = "99999", Practice = "001" };
        CatalogSeedData broken = Seed with { Tests = [.. Seed.Tests, test] };

        Assert.That(CatalogSeed.FindErrors(broken), Has.One.Contains("administrativa"));
    }

    private static TestCatalog SeedAsCatalog()
    {
        var practiceNames = Seed.Practices.ToDictionary(practice => practice.Code, practice => practice.Name, StringComparer.Ordinal);
        var tests = new List<MappedTest>();

        foreach (SeedTest test in Seed.Tests)
        {
            var determination = new Determination(test.Practice, practiceNames[test.Practice], test.Item);
            tests.Add(new MappedTest(test.Code, test.Name, test.Variant, test.Kind, determination, test.Verified, IsActive: true));
        }

        return new TestCatalog(tests);
    }
}
