using LabMiddleware.Domain.Cross;

namespace LabMiddleware.Domain.Tests.Cross;

/// <summary>La regla del apellido (D24; doc 06 §2.5; decisión de MATI del 03/12).</summary>
[TestFixture]
public class PatientNameMatcherTests
{
    private const string PatientName = "GÓMEZ PEREZ, MARÍA LAURA";

    [TestCase("")]
    [TestCase("GOMEZ")]
    [TestCase("gomez maria")]
    [TestCase("GÓMEZ")]
    [TestCase("GOMEZ ML")]
    [TestCase("DIL 1/5")]
    [TestCase("GOMEZ H12")]
    public void Contradicts_WordsInTheNameOrNotComparable_IsFalse(string extraText)
    {
        Assert.That(PatientNameMatcher.Contradicts(extraText, PatientName), Is.False);
    }

    [TestCase("LEZANO")]
    [TestCase("GOMEZ LEZANO")]
    [TestCase("GOM")]
    public void Contradicts_AWordNotInTheName_IsTrue(string extraText)
    {
        Assert.That(PatientNameMatcher.Contradicts(extraText, PatientName), Is.True);
    }

    [Test]
    public void Contradicts_NameWithCommaAfterTheSurname_ComparesTheSurname()
    {
        Assert.That(PatientNameMatcher.Contradicts("PEREZ", PatientName), Is.False);
    }

    [Test]
    public void Confirms_OnlyInitialsOrNothing_IsFalse()
    {
        Assert.That(PatientNameMatcher.Confirms("ML", PatientName), Is.False);
    }

    [Test]
    public void Confirms_SurnameInTheName_IsTrue()
    {
        Assert.That(PatientNameMatcher.Confirms("Gomez", PatientName), Is.True);
    }
}
