using LabMiddleware.Domain.Editing;
using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Domain.Tests.Editing;

/// <summary>El valor que se muestra, la marca única (D9) y el estado de la determinación (doc 06 §8).</summary>
[TestFixture]
public class DisplayedValueTests
{
    [Test]
    public void From_WithoutVersions_IsTheReceivedValueWithoutMark()
    {
        DisplayedValue shown = DisplayedValue.From(0.9m, "0.900000", ResultValueState.Original, isChosenAmongSeveral: false);

        Assert.That(shown, Is.EqualTo(new DisplayedValue(0.9m, null, false)));
    }

    [Test]
    public void From_WithFactor_IsCalculatedAndMarked()
    {
        DisplayedValue shown = DisplayedValue.From(0.9m, "0.900000", ResultValueState.Original.WithFactor(5m), false);

        Assert.That(shown, Is.EqualTo(new DisplayedValue(4.5m, null, true)));
    }

    [Test]
    public void From_WithCorrection_IsTheTypedValueAndMarked()
    {
        DisplayedValue shown = DisplayedValue.From(0.9m, "0.900000", ResultValueState.Original.WithCorrection("1,1", 1.1m), false);

        Assert.That(shown, Is.EqualTo(new DisplayedValue(1.1m, null, true)));
    }

    [Test]
    public void From_Doubtful_KeepsTheValueAndIsMarked()
    {
        DisplayedValue shown = DisplayedValue.From(0.9m, "0.900000", ResultValueState.Original.WithDoubtful(true), false);

        Assert.That(shown, Is.EqualTo(new DisplayedValue(0.9m, null, true)));
    }

    [Test]
    public void From_ChosenAmongSeveral_IsMarked()
    {
        // Decisión de MATI (03/12): toda elección entre duplicados lleva marca, también la LDL directa.
        DisplayedValue shown = DisplayedValue.From(95m, "95", ResultValueState.Original, isChosenAmongSeveral: true);

        Assert.That(shown.HasMark, Is.True);
    }

    [Test]
    public void From_NotANumber_ShowsTheTextAsReceived()
    {
        DisplayedValue shown = DisplayedValue.From(null, ">500", ResultValueState.Original, false);

        Assert.That(shown, Is.EqualTo(new DisplayedValue(null, ">500", false)));
    }

    [TestCase(0, false, false, DeterminationState.Pending)]
    [TestCase(1, false, false, DeterminationState.Received)]
    [TestCase(1, false, true, DeterminationState.InReview)]
    [TestCase(2, false, false, DeterminationState.InReview)]
    [TestCase(2, true, false, DeterminationState.Received)]
    [TestCase(2, true, true, DeterminationState.InReview)]
    public void Status_FromItsData(int results, bool hasChosen, bool hasOpenCase, DeterminationState expected)
    {
        Assert.That(DeterminationStatus.Decide(results, hasChosen, hasOpenCase), Is.EqualTo(expected));
    }

    [TestCase("1103", "481", "BT")]
    [TestCase("1104", "481", "BD")]
    [TestCase("10402", "876", null)]
    [TestCase("3910", "1035", null)]
    [TestCase("1331", "015", null)]
    [TestCase("193", "1931", null)]
    [TestCase("134", "133", null)]
    public void Operands_CalculatedDependsOnItsOperand(string calculatedTestCode, string practiceCode, string? panelItem)
    {
        Assert.That(CalculatedOperands.DependsOn(calculatedTestCode, new DeterminationKey(practiceCode, panelItem)), Is.True);
    }

    [TestCase("1103", "481", "GOT")]
    [TestCase("10402", "412", null)]
    [TestCase("902", "481", "BT")]
    [TestCase("1331", "15", null)]
    public void Operands_OtherDeterminationsOrMeasuredTests_DoNotDepend(string testCode, string practiceCode, string? panelItem)
    {
        Assert.That(CalculatedOperands.DependsOn(testCode, new DeterminationKey(practiceCode, panelItem)), Is.False);
    }
}
