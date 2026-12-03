using LabMiddleware.Domain.Cross;

namespace LabMiddleware.Domain.Tests.Cross;

/// <summary>Agrupación de resultados en muestras (R21; doc 06 §2).</summary>
[TestFixture]
public class SampleGroupingTests
{
    private static readonly SampleKey Sample21 = new(1, "21", "20261203080000", "167541 LEZANO");

    [Test]
    public void IsInconsistent_SameNumberSameDayOtherIdentification_IsTrue()
    {
        SampleKey retyped = Sample21 with { IdentificationText = "167514 LEZANO" };

        Assert.That(SampleGrouping.IsInconsistent(retyped, [Sample21]), Is.True);
    }

    [Test]
    public void IsInconsistent_SameNumberSameDayOtherTime_IsTrue()
    {
        SampleKey otherTime = Sample21 with { SampleTimeText = "20261203093000" };

        Assert.That(SampleGrouping.IsInconsistent(otherTime, [Sample21]), Is.True);
    }

    [Test]
    public void IsInconsistent_SameNumberAnotherDay_IsFalse()
    {
        // P3: el equipo puede reiniciar los números de muestra cada día.
        SampleKey nextDay = new(1, "21", "20261204080000", "167662 GIMENEZ");

        Assert.That(SampleGrouping.IsInconsistent(nextDay, [Sample21]), Is.False);
    }

    [Test]
    public void IsInconsistent_NoOtherSampleWithThatNumber_IsFalse()
    {
        Assert.That(SampleGrouping.IsInconsistent(Sample21, []), Is.False);
    }
}
