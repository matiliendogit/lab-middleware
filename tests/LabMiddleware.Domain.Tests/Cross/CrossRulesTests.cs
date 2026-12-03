using LabMiddleware.Domain.Catalog;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Domain.Samples;

namespace LabMiddleware.Domain.Tests.Cross;

/// <summary>La regla del cruce, rama por rama (doc 06 §3; D30). Pura: sin base.</summary>
[TestFixture]
public class CrossRulesTests
{
    private const long ResultId = 100;
    private const string PatientName = "LEZANO JUAN CARLOS";

    private static readonly DateTimeOffset ReceivedAt = new(2026, 12, 3, 10, 0, 0, TimeSpan.FromHours(-3));
    private static readonly TimeSpan Timeout = TimeSpan.FromHours(2);

    private static readonly Determination Urea = new("902", "UREA", null);
    private static readonly Determination Got = new("481", "HEPATOGRAMA", "GOT");
    private static readonly Determination Ldl = new("1040", "LDL", null);

    private static readonly TestCatalog Tests = new(
    [
        new MappedTest("902", "UREA", "biotecnica", TestKind.Measured, Urea, IsVerified: true, IsActive: true),
        new MappedTest("9021", "UREA WIENER", "wiener", TestKind.Measured, Urea, IsVerified: true, IsActive: false),
        new MappedTest("873", "GOT", "biotecnica", TestKind.Measured, Got, IsVerified: true, IsActive: true),
        new MappedTest("015", "ALB", "biotecnica", TestKind.Measured, new Determination("015", "ALB", null), IsVerified: false, IsActive: true),
        new MappedTest("876", "TG", "biotecnica", TestKind.Measured, new Determination("876", "TRIGLICERIDOS", null), IsVerified: true, IsActive: true),
        new MappedTest("1040", "LDL", "biotecnica", TestKind.Measured, Ldl, IsVerified: false, IsActive: true),
        new MappedTest("10402", "LDLc", null, TestKind.CalculatedByDevice, Ldl, IsVerified: false, IsActive: true),
    ]);

    [Test]
    public void Evaluate_ExactAndUniqueMatch_AssignsAutomatically()
    {
        CrossDecision decision = Evaluate(Result("902", "167541 LEZANO"), Protocol("167541", UreaDetermination()));

        Assert.That(decision, Is.EqualTo(new AssignResult(10, CrossRules.ExactUniqueRule, DeterminationState.Received, null)));
    }

    [Test]
    public void Evaluate_PanelItem_IsAssignedToItsItem()
    {
        var got = new CandidateDetermination(11, "481", "GOT", DeterminationState.Pending, []);

        CrossDecision decision = Evaluate(Result("873", "167541 LEZANO"), Protocol("167541", got));

        Assert.That(decision, Is.TypeOf<AssignResult>().With.Property(nameof(AssignResult.DeterminationId)).EqualTo(11));
    }

    [Test]
    public void Evaluate_ResultWithParseIssues_OpensACase()
    {
        CrossDecision decision = Evaluate(Result("902", "167541") with { HasParseIssues = true }, Protocol("167541", UreaDetermination()));

        Assert.That(TypeOf(decision), Is.EqualTo(ReviewCaseType.ResultWithParseIssues));
    }

    [Test]
    public void Evaluate_Retransmission_OpensACaseAndIsNotAssigned()
    {
        CrossDecision decision = Evaluate(Result("902", "167541") with { IsRetransmission = true }, Protocol("167541", UreaDetermination()));

        Assert.That(TypeOf(decision), Is.EqualTo(ReviewCaseType.RetransmissionProbable));
    }

    [Test]
    public void Evaluate_UnknownCodeWithoutTheLeadingZero_SuggestsTheMappedOne()
    {
        CrossDecision decision = Evaluate(Result("15", "167541"), Protocol("167541", UreaDetermination()));

        var opened = (OpenResultCase)decision;
        Assert.That(opened.Type, Is.EqualTo(ReviewCaseType.UnknownTestCode));
        Assert.That(opened.Proposal.SimilarTestCode, Is.EqualTo("015"));
    }

    [Test]
    public void Evaluate_ProtocolNotArrivedYet_Waits()
    {
        CrossDecision decision = CrossRules.Evaluate(Result("902", "167541"), Tests, [], ReceivedAt.AddMinutes(119), Timeout);

        Assert.That(decision, Is.TypeOf<AwaitProtocol>());
    }

    [Test]
    public void Evaluate_ProtocolNotArrivedAfterTwoHours_IsUnassignedWithTheNumberProposed()
    {
        CrossDecision decision = CrossRules.Evaluate(Result("902", "167541"), Tests, [], ReceivedAt.AddHours(2), Timeout);

        var opened = (OpenResultCase)decision;
        Assert.That(opened.Type, Is.EqualTo(ReviewCaseType.ProtocolNotFound));
        Assert.That(opened.Proposal.ProtocolNumbers, Is.EqualTo(new[] { "167541" }));
    }

    [Test]
    public void Evaluate_InactiveVariant_IsUnassignedWithItsProtocolProposed()
    {
        CrossDecision decision = Evaluate(Result("9021", "167541"), Protocol("167541", UreaDetermination()));

        var opened = (OpenResultCase)decision;
        Assert.That(opened.Type, Is.EqualTo(ReviewCaseType.InactiveVariant));
        Assert.That(opened.Proposal.PreselectedProtocolNumber, Is.EqualTo("167541"));
    }

    [Test]
    public void Evaluate_TestNotRequested_IsUnassigned()
    {
        var got = new CandidateDetermination(11, "481", "GOT", DeterminationState.Pending, []);

        CrossDecision decision = Evaluate(Result("902", "167541"), Protocol("167541", got));

        Assert.That(TypeOf(decision), Is.EqualTo(ReviewCaseType.TestNotRequested));
    }

    [Test]
    public void Evaluate_SeveralProtocolsAndOnlyOneRequestsTheTest_ProposesThatOne()
    {
        // D26 y escenario 17: nunca se asigna solo; se preselecciona el único que la pide.
        CandidateProtocol withoutUrea = Protocol("167604", new CandidateDetermination(11, "481", "GOT", DeterminationState.Pending, []));
        CandidateProtocol withUrea = Protocol("167605", UreaDetermination());

        CrossDecision decision = CrossRules.Evaluate(Result("902", "167604/5 PEREZ"), Tests, [withoutUrea, withUrea], ReceivedAt, Timeout);

        var opened = (OpenResultCase)decision;
        Assert.That(opened.Type, Is.EqualTo(ReviewCaseType.SeveralProtocols));
        Assert.That(opened.Proposal.PreselectedProtocolNumber, Is.EqualTo("167605"));
    }

    [Test]
    public void Evaluate_SeveralProtocolsThatBothRequestTheTest_PreselectsNone()
    {
        CrossDecision decision = CrossRules.Evaluate(
            Result("902", "167604/5"), Tests, [Protocol("167604", UreaDetermination()), Protocol("167605", UreaDetermination())], ReceivedAt, Timeout);

        var opened = (OpenResultCase)decision;
        Assert.That(opened.Proposal.ProtocolNumbers, Is.EqualTo(new[] { "167604", "167605" }));
        Assert.That(opened.Proposal.PreselectedProtocolNumber, Is.Null);
    }

    [Test]
    public void Evaluate_DeterminationWithAResultAlready_IsADuplicateInReviewWithoutPreselection()
    {
        // R18 y D33: se conservan los dos; sin una dilución manual, no se elige ninguno.
        CandidateDetermination urea = UreaDetermination(new AssignedResult(50, IsManualDilution: false, "902"));

        CrossDecision decision = Evaluate(Result("902", "167541"), Protocol("167541", urea));

        var assigned = (AssignResult)decision;
        Assert.That(assigned.NewState, Is.EqualTo(DeterminationState.InReview));
        Assert.That(assigned.Case?.Type, Is.EqualTo(ReviewCaseType.Duplicate));
        Assert.That(assigned.Case?.Proposal.ResultIds, Is.EqualTo(new long[] { 50, ResultId }));
        Assert.That(assigned.Case?.Proposal.PreselectedResultId, Is.Null);
    }

    [Test]
    public void Evaluate_DilutedDuplicate_PreselectsTheManualDilution()
    {
        // D25 y escenario 18: la muestra con DIL 1/5 se preselecciona.
        CandidateDetermination urea = UreaDetermination(new AssignedResult(50, IsManualDilution: false, "902"));

        CrossDecision decision = Evaluate(Result("902", "167541 DIL 1/5"), Protocol("167541", urea));

        Assert.That(((AssignResult)decision).Case?.Proposal.PreselectedResultId, Is.EqualTo(ResultId));
    }

    [Test]
    public void Evaluate_SingleManualDilution_IsAssignedWithTheFactorToConfirm()
    {
        CrossDecision decision = Evaluate(Result("902", "167541 DIL 1/5"), Protocol("167541", UreaDetermination()));

        var assigned = (AssignResult)decision;
        Assert.That(assigned.NewState, Is.EqualTo(DeterminationState.InReview));
        Assert.That(assigned.Case?.Type, Is.EqualTo(ReviewCaseType.DilutionToConfirm));
    }

    [Test]
    public void Evaluate_DeterminationDoneByAnotherDevice_IsNotATarget()
    {
        var urea = new CandidateDetermination(10, "902", null, DeterminationState.NotDoneByThisDevice, []);

        CrossDecision decision = Evaluate(Result("902", "167541"), Protocol("167541", urea));

        Assert.That(TypeOf(decision), Is.EqualTo(ReviewCaseType.TestNotRequested));
    }

    [Test]
    public void Evaluate_SurnameNotInThePatientName_IsUnassignedWithItsProtocolProposed()
    {
        // D24 y escenario 4: el número existe, pero el apellido tipeado es de otro paciente.
        CrossDecision decision = Evaluate(Result("902", "167541 GOMEZ"), Protocol("167541", UreaDetermination()));

        var opened = (OpenResultCase)decision;
        Assert.That(opened.Type, Is.EqualTo(ReviewCaseType.SurnameMismatch));
        Assert.That(opened.Proposal.PreselectedProtocolNumber, Is.EqualTo("167541"));
    }

    [Test]
    public void Evaluate_SurnameWithAnInitial_IsAssigned()
    {
        CrossDecision decision = Evaluate(Result("902", "167541 LEZANO JC"), Protocol("167541", UreaDetermination()));

        Assert.That(decision, Is.TypeOf<AssignResult>());
    }

    [Test]
    public void Evaluate_CalculatedLdlOutsideTheCriteria_IsAssignedInReview()
    {
        // D23 y escenario 13: se usa el valor del equipo, pero queda en revisión para medir la directa.
        ResultToCross ldl = Result("10402", "167541") with { ValueDecimal = 130m, SampleValues = [new SampleValue("876", 100m, "mg/dL")] };

        CrossDecision decision = Evaluate(ldl, Protocol("167541", LdlDetermination()));

        var assigned = (AssignResult)decision;
        Assert.That(assigned.NewState, Is.EqualTo(DeterminationState.InReview));
        Assert.That(assigned.Case?.Type, Is.EqualTo(ReviewCaseType.LdlCriteriaNotMet));
    }

    [Test]
    public void Evaluate_DirectLdlAfterTheCalculated_PreselectsTheDirect()
    {
        // Doc 06 §6bis y escenario 20: el duplicado entre la calculada y la medida propone la medida.
        CandidateDetermination ldl = LdlDetermination(new AssignedResult(50, IsManualDilution: false, "10402"));

        CrossDecision decision = Evaluate(Result("1040", "167541"), Protocol("167541", ldl));

        var assigned = (AssignResult)decision;
        Assert.That(assigned.Case?.Type, Is.EqualTo(ReviewCaseType.Duplicate));
        Assert.That(assigned.Case?.Proposal.PreselectedResultId, Is.EqualTo(ResultId));
    }

    [Test]
    public void Evaluate_TwoMeasuredLdl_PreselectsNone()
    {
        CandidateDetermination ldl = LdlDetermination(new AssignedResult(50, IsManualDilution: false, "1040"));

        CrossDecision decision = Evaluate(Result("1040", "167541"), Protocol("167541", ldl));

        Assert.That(((AssignResult)decision).Case?.Proposal.PreselectedResultId, Is.Null);
    }

    [Test]
    public void EvaluateManual_SurnameMismatch_IsAssignedBecauseTheOperatorDecides()
    {
        CrossDecision decision = CrossRules.EvaluateManual(Result("902", "167541 GOMEZ"), Tests, Protocol("167541", UreaDetermination()));

        Assert.That(decision, Is.EqualTo(new AssignResult(10, CrossRules.ManualRule, DeterminationState.Received, null)));
    }

    [Test]
    public void EvaluateManual_InactiveVariant_IsAssigned()
    {
        CrossDecision decision = CrossRules.EvaluateManual(Result("9021", "167541"), Tests, Protocol("167541", UreaDetermination()));

        Assert.That(decision, Is.TypeOf<AssignResult>());
    }

    [Test]
    public void EvaluateManual_TestNotRequested_IsNotPossible()
    {
        // Regla 8: la determinación sale del mapeo, nunca de lo que elija el operador.
        var got = new CandidateDetermination(11, "481", "GOT", DeterminationState.Pending, []);

        CrossDecision decision = CrossRules.EvaluateManual(Result("902", "167541"), Tests, Protocol("167541", got));

        Assert.That(TypeOf(decision), Is.EqualTo(ReviewCaseType.TestNotRequested));
    }

    [Test]
    public void EvaluateManual_UnknownCode_IsNotPossible()
    {
        CrossDecision decision = CrossRules.EvaluateManual(Result("15", "167541"), Tests, Protocol("167541", UreaDetermination()));

        Assert.That(TypeOf(decision), Is.EqualTo(ReviewCaseType.UnknownTestCode));
    }

    [Test]
    public void EvaluateManual_DeterminationWithAResult_IsAManualDuplicate()
    {
        CandidateDetermination urea = UreaDetermination(new AssignedResult(50, IsManualDilution: false, "902"));

        var assigned = (AssignResult)CrossRules.EvaluateManual(Result("902", "167541"), Tests, Protocol("167541", urea));

        Assert.That(assigned.Rule, Is.EqualTo(CrossRules.ManualRule));
        Assert.That(assigned.Case?.Type, Is.EqualTo(ReviewCaseType.Duplicate));
    }

    private static CandidateDetermination LdlDetermination(params AssignedResult[] assigned)
    {
        return new CandidateDetermination(12, "1040", null, assigned.Length > 0 ? DeterminationState.Received : DeterminationState.Pending, assigned);
    }

    private static CrossDecision Evaluate(ResultToCross result, CandidateProtocol protocol)
    {
        return CrossRules.Evaluate(result, Tests, [protocol], ReceivedAt, Timeout);
    }

    private static ResultToCross Result(string testCode, string identificationText)
    {
        SampleIdentification identification = ProtocolNumberParser.Parse(identificationText);
        return new ResultToCross(ResultId, testCode, identification, HasParseIssues: false, IsRetransmission: false, ReceivedAt, ValueDecimal: 30m, Unit: "mg/dL", SampleValues: []);
    }

    private static CandidateDetermination UreaDetermination(params AssignedResult[] assigned)
    {
        return new CandidateDetermination(10, "902", null, assigned.Length > 0 ? DeterminationState.Received : DeterminationState.Pending, assigned);
    }

    private static CandidateProtocol Protocol(string number, params CandidateDetermination[] determinations)
    {
        return new CandidateProtocol(1, number, PatientName, determinations);
    }

    private static ReviewCaseType? TypeOf(CrossDecision decision)
    {
        return decision is OpenResultCase opened ? opened.Type : null;
    }
}
