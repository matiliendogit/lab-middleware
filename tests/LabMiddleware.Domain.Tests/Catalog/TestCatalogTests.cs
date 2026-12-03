using LabMiddleware.Domain.Catalog;

namespace LabMiddleware.Domain.Tests.Catalog;

/// <summary>
/// Del código de prueba del equipo a su determinación (R27; doc 09). Un código desconocido nunca falla (doc 11, H6).
/// </summary>
[TestFixture]
public class TestCatalogTests
{
    private static readonly Determination Albumin = new("015", "ALB", PanelItem: null);
    private static readonly Determination Urea = new("902", "UREA", PanelItem: null);

    private static readonly TestCatalog Catalog = new(
    [
        new MappedTest("015", "ALB", "biotecnica", TestKind.Measured, Albumin, IsVerified: false, IsActive: true),
        new MappedTest("902", "UREA", "biotecnica", TestKind.Measured, Urea, IsVerified: true, IsActive: true),
        new MappedTest("9021", "UREA WIENER", "wiener", TestKind.Measured, Urea, IsVerified: true, IsActive: false),
    ]);

    [Test]
    public void Resolve_MappedCode_ReturnsItsTest()
    {
        TestResolution resolution = Catalog.Resolve("9021");

        Assert.That(resolution.IsMapped, Is.True);
        Assert.That(resolution.Test?.Determination, Is.EqualTo(Urea));
    }

    [Test]
    public void Resolve_MappedCodeOfAnInactiveVariant_StillSaysWhatItIs()
    {
        // D22: decidir qué hacer con una variante inactiva es del cruce (H8); el mapeo solo informa.
        TestResolution resolution = Catalog.Resolve("9021");

        Assert.That(resolution.Test?.IsActive, Is.False);
    }

    [Test]
    public void Resolve_UnknownCode_IsNotMappedAndDoesNotThrow()
    {
        TestResolution resolution = Catalog.Resolve("99999");

        Assert.That(resolution.IsMapped, Is.False);
        Assert.That(resolution.SimilarTestCode, Is.Null);
    }

    [Test]
    public void Resolve_CodeWithoutTheLeadingZero_IsNotMappedButSuggestsTheMappedOne()
    {
        // Q25 y doc 09 §3.2: si el equipo manda "15" y está mapeado "015", se sugiere; no se asigna solo.
        TestResolution resolution = Catalog.Resolve("15");

        Assert.That(resolution.IsMapped, Is.False);
        Assert.That(resolution.SimilarTestCode, Is.EqualTo("015"));
    }

    [Test]
    public void Resolve_CodeWithOneDigitMore_SuggestsNothing()
    {
        // Doc 06 §6bis: de un dígito de más (9022) no se deduce ninguna variante.
        TestResolution resolution = Catalog.Resolve("9022");

        Assert.That(resolution.IsMapped, Is.False);
        Assert.That(resolution.SimilarTestCode, Is.Null);
    }

    [Test]
    public void Resolve_EmptyCode_IsNotMapped()
    {
        TestResolution resolution = Catalog.Resolve(string.Empty);

        Assert.That(resolution.IsMapped, Is.False);
    }
}
