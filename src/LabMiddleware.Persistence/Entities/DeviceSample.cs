namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Una muestra del equipo (doc 03 <c>muestra_equipo</c>): agrupa los resultados con el mismo equipo, número de
/// muestra (OBR-3), hora (OBR-7) y PID-5 (R21). Varias muestras del mismo protocolo son normales (D24).
/// </summary>
public sealed class DeviceSample
{
    public long Id { get; set; }

    public int DeviceId { get; set; }

    public required string SampleNumber { get; set; }

    public required string SampleTimeText { get; set; }

    public required string IdentificationText { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
