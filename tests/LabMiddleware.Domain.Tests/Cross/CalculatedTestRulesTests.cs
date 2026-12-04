using LabMiddleware.Domain.Catalog;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Samples;

namespace LabMiddleware.Domain.Tests.Cross;

/// <summary>Los criterios del laboratorio para las calculadas por el equipo (D23; doc 06 §6bis), con sus límites.</summary>
[TestFixture]
public class CalculatedTestRulesTests
{
    private static readonly Determination LdlDetermination = new("1040", "LDL", null);
    private static readonly Determination CorrectedCalciumDetermination = new("1331", "Ca corregido", null);

    private static readonly MappedTest CalculatedLdl = new("10402", "LDLc", null, TestKind.CalculatedByDevice, LdlDetermination, false, true);
    private static readonly MappedTest MeasuredLdl = new("1040", "LDL", "biotecnica", TestKind.Measured, LdlDetermination, false, true);
    private static readonly MappedTest CorrectedCalcium = new("1331", "Ca corregido", null, TestKind.CalculatedByDevice, CorrectedCalciumDetermination, false, true);

    private static readonly TestCatalog Tests = new(
    [
        CalculatedLdl,
        MeasuredLdl,
        CorrectedCalcium,
        new MappedTest("876", "TG", "biotecnica", TestKind.Measured, new Determination("876", "TRIGLICERIDOS", null), true, true),
        new MappedTest("8761", "TG WIENER", "wiener", TestKind.Measured, new Determination("876", "TRIGLICERIDOS", null), true, true),
        new MappedTest("015", "ALB", "biotecnica", TestKind.Measured, new Determination("015", "ALB", null), false, true),
    ]);

    [TestCase(100, 149.99)]
    [TestCase(70.01, 100)]
    [TestCase(119.99, 100)]
    public void Ldl_InsideTheCriteria_HasNoCase(decimal ldl, decimal triglycerides)
    {
        DeterminationCase? found = CalculatedTestRules.Check(CalculatedLdl, LdlResult(ldl, Triglycerides(triglycerides)), Tests);

        Assert.That(found, Is.Null);
    }

    [TestCase(100, 150)]
    [TestCase(70, 100)]
    [TestCase(120, 100)]
    [TestCase(130, 180)]
    public void Ldl_OnOrOutsideALimit_AsksForTheDirectLdl(decimal ldl, decimal triglycerides)
    {
        // [Lab] Q18: los límites no entran (TG < 150 y 70 < LDL < 120).
        DeterminationCase? found = CalculatedTestRules.Check(CalculatedLdl, LdlResult(ldl, Triglycerides(triglycerides)), Tests);

        Assert.That(found?.Type, Is.EqualTo(ReviewCaseType.LdlCriteriaNotMet));
    }

    [Test]
    public void Ldl_TriglyceridesFromAnotherVariant_AreUsed()
    {
        DeterminationCase? found = CalculatedTestRules.Check(CalculatedLdl, LdlResult(100m, new SampleValue("8761", 200m, "mg/dL")), Tests);

        Assert.That(found?.Type, Is.EqualTo(ReviewCaseType.LdlCriteriaNotMet));
    }

    [Test]
    public void Ldl_WithoutTriglycerides_CannotBeVerified()
    {
        DeterminationCase? found = CalculatedTestRules.Check(CalculatedLdl, LdlResult(100m), Tests);

        Assert.That(found?.Type, Is.EqualTo(ReviewCaseType.CalculatedCriteriaUnverifiable));
    }

    [Test]
    public void Ldl_TriglyceridesInAnotherUnit_CannotBeVerified()
    {
        // P-D4: 1,2 g/L no se compara contra 150 mg/dL.
        DeterminationCase? found = CalculatedTestRules.Check(CalculatedLdl, LdlResult(100m, new SampleValue("876", 1.2m, "g/L")), Tests);

        Assert.That(found?.Type, Is.EqualTo(ReviewCaseType.CalculatedCriteriaUnverifiable));
    }

    [Test]
    public void Ldl_Measured_HasNoCase()
    {
        DeterminationCase? found = CalculatedTestRules.Check(MeasuredLdl, LdlResult(200m, Triglycerides(300m)), Tests);

        Assert.That(found, Is.Null);
    }

    [Test]
    public void CorrectedCalcium_WithAlbuminBelowFour_HasNoCase()
    {
        DeterminationCase? found = CalculatedTestRules.Check(CorrectedCalcium, CalciumResult(new SampleValue("015", 3.99m, "g/dL")), Tests);

        Assert.That(found, Is.Null);
    }

    [TestCase(4)]
    [TestCase(4.2)]
    public void CorrectedCalcium_WithAlbuminFourOrMore_DoesNotApply(decimal albumin)
    {
        DeterminationCase? found = CalculatedTestRules.Check(CorrectedCalcium, CalciumResult(new SampleValue("015", albumin, "g/dL")), Tests);

        Assert.That(found?.Type, Is.EqualTo(ReviewCaseType.CorrectedCalciumNotApplicable));
    }

    [Test]
    public void CorrectedCalcium_WithoutAlbumin_CannotBeVerified()
    {
        DeterminationCase? found = CalculatedTestRules.Check(CorrectedCalcium, CalciumResult(), Tests);

        Assert.That(found?.Type, Is.EqualTo(ReviewCaseType.CalculatedCriteriaUnverifiable));
    }

    private static SampleValue Triglycerides(decimal value)
    {
        return new SampleValue("876", value, "mg/dL");
    }

    private static ResultToCross LdlResult(decimal ldl, params SampleValue[] sampleValues)
    {
        return Result("10402", ldl, "mg/dL", sampleValues);
    }

    private static ResultToCross CalciumResult(params SampleValue[] sampleValues)
    {
        return Result("1331", 9.1m, "mg/dL", sampleValues);
    }

    private static ResultToCross Result(string testCode, decimal value, string unit, SampleValue[] sampleValues)
    {
        SampleIdentification identification = ProtocolNumberParser.Parse("167700");
        DateTimeOffset receivedAt = new(2026, 12, 3, 10, 0, 0, TimeSpan.FromHours(-3));
        return new ResultToCross(1, testCode, identification, false, false, receivedAt, value, unit, sampleValues);
    }
}
