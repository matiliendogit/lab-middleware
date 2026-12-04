using LabMiddleware.Domain.Retention;

namespace LabMiddleware.Domain.Tests.Retention;

/// <summary>La jornada de 7:00 a 7:00 y el límite de la purga (doc 03 §6, D20).</summary>
[TestFixture]
[SetCulture("es-AR")]
public class WorkdayTests
{
    private static readonly TimeOnly Seven = new(7, 0);

    [Test]
    public void Of_At0650_IsThePreviousDay()
    {
        Assert.That(Workday.Of(new DateTime(2026, 12, 1, 6, 50, 0), Seven), Is.EqualTo(new DateOnly(2026, 11, 30)));
    }

    [Test]
    public void Of_At0705_IsTheSameDay()
    {
        Assert.That(Workday.Of(new DateTime(2026, 12, 1, 7, 5, 0), Seven), Is.EqualTo(new DateOnly(2026, 12, 1)));
    }

    [Test]
    public void PurgeCutoff_OnDayD_IsTheStartOfDayDMinus1()
    {
        // A las 7:00 del 3/12 se purga la jornada del 1/12 (D-2): todo lo anterior al 2/12 a las 7:00.
        Assert.That(Workday.PurgeCutoff(new DateTime(2026, 12, 3, 7, 0, 0), Seven), Is.EqualTo(new DateTime(2026, 12, 2, 7, 0, 0)));
    }

    [Test]
    public void PurgeCutoff_KeepsWhatArrivedAt0650UntilWorkdayDPlus2()
    {
        // Llegó el 1/12 a las 6:50: es de la jornada del 30/11, sigue el 1/12 y se purga recién el 2/12 a las 7:00.
        var arrived = new DateTime(2026, 12, 1, 6, 50, 0);

        Assert.That(arrived < Workday.PurgeCutoff(new DateTime(2026, 12, 1, 23, 0, 0), Seven), Is.False);
        Assert.That(arrived < Workday.PurgeCutoff(new DateTime(2026, 12, 2, 7, 0, 0), Seven), Is.True);
    }

    [Test]
    public void NextStart_Before0700_IsTodayAt0700()
    {
        Assert.That(Workday.NextStart(new DateTime(2026, 12, 3, 6, 0, 0), Seven), Is.EqualTo(new DateTime(2026, 12, 3, 7, 0, 0)));
    }
}
