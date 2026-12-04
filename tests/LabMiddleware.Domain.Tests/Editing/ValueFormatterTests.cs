using LabMiddleware.Domain.Cross;
using LabMiddleware.Domain.Editing;
using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Domain.Tests.Editing;

/// <summary>El texto de los valores (D21, R25; decisión de MATI del 03/12), la bandeja y el avance del protocolo.</summary>
[TestFixture]
[SetCulture("es-AR")]
public class ValueFormatterTests
{
    [TestCase("0.900000", null, "0,9")]
    [TestCase("37.000000", null, "37")]
    [TestCase("1234.5", null, "1234,5")]
    [TestCase("0.00001", null, "0,00001")]
    [TestCase("1.235", 2, "1,24")]
    [TestCase("1.225", 2, "1,23")]
    [TestCase("0.9", 2, "0,90")]
    [TestCase("112.5", 0, "113")]
    [TestCase("1234.5", 1, "1234,5")]
    public void Format_UsesCommaWithoutThousandsAndTheMappingDecimals(string value, int? decimals, string expected)
    {
        decimal number = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

        Assert.That(ValueFormatter.Format(number, decimals), Is.EqualTo(expected));
    }

    [Test]
    [SetCulture("")]
    public void Format_IsTheSameWithTheInvariantCulture()
    {
        Assert.That(ValueFormatter.Format(0.85m, 2), Is.EqualTo("0,85"));
    }

    [Test]
    public void Format_NotANumber_IsTheTextAsReceived()
    {
        Assert.That(ValueFormatter.Format(new DisplayedValue(null, ">500", false), 2), Is.EqualTo(">500"));
    }

    [TestCase(ReviewCaseType.ProtocolNotFound, ReviewTab.Unassigned)]
    [TestCase(ReviewCaseType.UnassignedByOperator, ReviewTab.Unassigned)]
    [TestCase(ReviewCaseType.SurnameMismatch, ReviewTab.Review)]
    [TestCase(ReviewCaseType.Duplicate, ReviewTab.Review)]
    [TestCase(ReviewCaseType.PdfRejected, ReviewTab.Review)]
    public void ReviewTab_FollowsDoc07(ReviewCaseType type, ReviewTab expected)
    {
        Assert.That(ReviewTabs.Of(type), Is.EqualTo(expected));
    }

    [Test]
    public void Progress_CountsOnlyWhatThisDeviceDoes()
    {
        ProtocolProgress progress = ProtocolProgress.Of(
            [DeterminationState.Received, DeterminationState.Pending, DeterminationState.NotDoneByThisDevice]);

        Assert.That(progress, Is.EqualTo(new ProtocolProgress(1, 2, ProtocolStatus.Partial)));
    }

    [Test]
    public void Progress_InReviewWinsOverComplete()
    {
        ProtocolProgress progress = ProtocolProgress.Of([DeterminationState.Received, DeterminationState.InReview]);

        Assert.That(progress.Status, Is.EqualTo(ProtocolStatus.InReview));
    }

    [Test]
    public void Progress_AllReceived_IsComplete()
    {
        ProtocolProgress progress = ProtocolProgress.Of([DeterminationState.Received, DeterminationState.UnknownPractice]);

        Assert.That(progress, Is.EqualTo(new ProtocolProgress(1, 1, ProtocolStatus.Complete)));
    }
}
