using LabMiddleware.Domain.Catalog;
using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Protocols;
using LabMiddleware.Domain.Samples;

namespace LabMiddleware.Domain.Tests.Cross;

/// <summary>El orden y los motivos de las sugerencias (doc 06 §4): sin pesos, primero el apellido.</summary>
[TestFixture]
public class ProtocolSuggestionsTests
{
    private static readonly Determination Urea = new("902", "UREA", null);
    private static readonly MappedTest UreaTest = new("902", "UREA", "biotecnica", TestKind.Measured, Urea, true, true);

    [Test]
    public void Build_SurnameMatch_GoesFirstWithItsReasons()
    {
        CandidateProtocol other = Protocol(1, "167540", "GOMEZ ANA", WithUrea());
        CandidateProtocol sameSurname = Protocol(2, "167541", "LEZANO JUAN", WithUrea());

        List<ProtocolSuggestion> suggestions = ProtocolSuggestions.Build(Result("167542 LEZANO"), UreaTest, [other, sameSurname]);

        Assert.That(suggestions[0].Number, Is.EqualTo("167541"));
        Assert.That(suggestions[0].Reasons, Is.EqualTo(new[]
        {
            ProtocolSuggestions.SimilarNumberReason,
            ProtocolSuggestions.SurnameMatchesReason,
            ProtocolSuggestions.RequestsTheTestReason,
        }));
    }

    [Test]
    public void Build_WithoutSurname_TheOneThatRequestsTheTestGoesFirst()
    {
        CandidateProtocol withoutUrea = Protocol(1, "167540", "GOMEZ ANA");
        CandidateProtocol withUrea = Protocol(2, "167543", "PEREZ LUIS", WithUrea());

        List<ProtocolSuggestion> suggestions = ProtocolSuggestions.Build(Result("167542"), UreaTest, [withoutUrea, withUrea]);

        Assert.That(suggestions.Select(s => s.Number), Is.EqualTo(new[] { "167543", "167540" }));
        Assert.That(suggestions[1].Reasons, Is.EqualTo(new[] { ProtocolSuggestions.SimilarNumberReason }));
    }

    [Test]
    public void Build_TestAlreadyWithAResult_DoesNotCountAsRequested()
    {
        var withResult = new CandidateDetermination(10, "902", null, DeterminationState.Received, [new AssignedResult(50, false, "902")]);

        List<ProtocolSuggestion> suggestions = ProtocolSuggestions.Build(Result("167542"), UreaTest, [Protocol(1, "167541", "LEZANO JUAN", withResult)]);

        Assert.That(suggestions[0].Reasons, Does.Not.Contain(ProtocolSuggestions.RequestsTheTestReason));
    }

    private static CandidateDetermination WithUrea()
    {
        return new CandidateDetermination(10, "902", null, DeterminationState.Pending, []);
    }

    private static CandidateProtocol Protocol(long id, string number, string patientName, params CandidateDetermination[] determinations)
    {
        return new CandidateProtocol(id, number, patientName, determinations);
    }

    private static ResultToCross Result(string identificationText)
    {
        SampleIdentification identification = ProtocolNumberParser.Parse(identificationText);
        DateTimeOffset receivedAt = new(2026, 12, 3, 10, 0, 0, TimeSpan.FromHours(-3));
        return new ResultToCross(100, "902", identification, false, false, receivedAt, 30m, "mg/dL", []);
    }
}
