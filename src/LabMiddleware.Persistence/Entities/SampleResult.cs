namespace LabMiddleware.Persistence.Entities;

/// <summary>En qué muestra está cada resultado. Un resultado con fila acá ya está agrupado.</summary>
public sealed class SampleResult
{
    public long ReceivedResultId { get; set; }

    public long DeviceSampleId { get; set; }
}
