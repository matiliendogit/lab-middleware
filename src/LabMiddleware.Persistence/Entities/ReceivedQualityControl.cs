namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Un control de calidad tal como llegó (doc 03, <c>control_recibido</c>). Nunca se asigna a un protocolo (R15):
/// no tiene relación con nada de pacientes.
/// </summary>
public sealed class ReceivedQualityControl
{
    public long Id { get; set; }

    public long RawMessageId { get; set; }

    public int DeviceId { get; set; }

    /// <summary>Código de la prueba en el control; puede no coincidir con el de pacientes (doc 09 §3.1).</summary>
    public required string TestCode { get; set; }

    public required string TestName { get; set; }

    public required string ControlTimeText { get; set; }

    public required string ControlName { get; set; }

    public required string Lot { get; set; }

    public required string ExpirationText { get; set; }

    public required string Level { get; set; }

    public required string MeanText { get; set; }

    public decimal? Mean { get; set; }

    public required string StandardDeviationText { get; set; }

    public decimal? StandardDeviation { get; set; }

    public required string ResultText { get; set; }

    public decimal? Result { get; set; }

    public required string Unit { get; set; }
}
