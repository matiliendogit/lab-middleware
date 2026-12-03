namespace LabMiddleware.Instruments.Bs200e.Tests.TestData;

/// <summary>
/// Reloj de prueba: siempre devuelve la hora que se le fijó. La zona es UTC, así que la "hora local"
/// es exactamente la fijada y el ACK lleva esa hora en MSH-7.
/// </summary>
internal sealed class FixedTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public FixedTimeProvider(DateTime localTime)
    {
        SetLocalTime(localTime);
    }

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public void SetLocalTime(DateTime localTime)
    {
        _now = new DateTimeOffset(localTime, TimeSpan.Zero);
    }

    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }
}
