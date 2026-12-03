namespace LabMiddleware.TestSupport;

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

    /// <summary>Adelanta el reloj, por ejemplo para pasar el tiempo de espera de un protocolo.</summary>
    public void Advance(TimeSpan delta)
    {
        _now = _now.Add(delta);
    }

    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }
}
