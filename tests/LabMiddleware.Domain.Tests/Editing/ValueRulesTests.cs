using LabMiddleware.Domain.Editing;

namespace LabMiddleware.Domain.Tests.Editing;

/// <summary>Factor de dilución, número tipeado y estado de cada versión (doc 06 §6.1 y §7; D8; D21).</summary>
[TestFixture]
[SetCulture("es-AR")]
public class ValueRulesTests
{
    [TestCase(1.01)]
    [TestCase(5)]
    [TestCase(2.5)]
    public void DilutionFactor_GreaterThanOne_IsValid(decimal factor)
    {
        Assert.That(DilutionFactor.IsValid(factor), Is.True);
    }

    [TestCase(1)]
    [TestCase(0.5)]
    [TestCase(0)]
    [TestCase(-5)]
    public void DilutionFactor_OneOrLess_IsNotValid(decimal factor)
    {
        Assert.That(DilutionFactor.IsValid(factor), Is.False);
    }

    [Test]
    public void DilutionFactor_Apply_IsExactWithoutRounding()
    {
        Assert.That(DilutionFactor.Apply(1.23m, 5m), Is.EqualTo(6.15m));
        Assert.That(DilutionFactor.Apply(0.333m, 3m), Is.EqualTo(0.999m));
    }

    [TestCase("1,25", 1.25)]
    [TestCase("1.25", 1.25)]
    [TestCase(" 12 ", 12)]
    [TestCase("0,5", 0.5)]
    [TestCase("-3,2", -3.2)]
    public void OperatorNumber_CommaOrDot_IsTheSameNumber(string text, decimal expected)
    {
        bool parsed = OperatorNumberParser.TryParse(text, out decimal value);

        Assert.That(parsed, Is.True);
        Assert.That(value, Is.EqualTo(expected));
    }

    [TestCase("1.250,5")]
    [TestCase("1,250.5")]
    [TestCase("1.250.000")]
    [TestCase("")]
    [TestCase("abc")]
    [TestCase("1e3")]
    [TestCase(">500")]
    public void OperatorNumber_ThousandsSeparatorOrText_IsRejected(string text)
    {
        Assert.That(OperatorNumberParser.TryParse(text, out _), Is.False);
    }

    [Test]
    public void State_FactorReplacesACorrection()
    {
        ResultValueState corrected = ResultValueState.Original.WithCorrection("1,1", 1.1m);

        ResultValueState diluted = corrected.WithFactor(5m);

        Assert.That(diluted, Is.EqualTo(new ResultValueState(5m, null, null, false)));
    }

    [Test]
    public void State_CorrectionReplacesTheFactorAndKeepsDoubtful()
    {
        ResultValueState dilutedAndDoubtful = ResultValueState.Original.WithFactor(5m).WithDoubtful(true);

        ResultValueState corrected = dilutedAndDoubtful.WithCorrection("7", 7m);

        Assert.That(corrected, Is.EqualTo(new ResultValueState(null, "7", 7m, true)));
    }

    [Test]
    public void State_Original_HasNoChanges()
    {
        Assert.That(ResultValueState.Original.HasChanges, Is.False);
        Assert.That(ResultValueState.Original.WithDoubtful(true).HasChanges, Is.True);
    }
}
