using LabMiddleware.Application.Results;

namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Lee un mensaje de control de calidad (MSH-16 = 2). Solo trae MSH y OBR, y los campos del OBR
/// significan otra cosa que en un mensaje de paciente (base §7).
/// </summary>
internal static class QualityControlReader
{
    /// <summary>Devuelve el control, o null si el mensaje no trae OBR.</summary>
    public static QualityControlResult? Read(IReadOnlyList<Hl7Segment> segments)
    {
        Hl7Segment? obr = null;
        foreach (Hl7Segment segment in segments)
        {
            if (segment.Name == "OBR")
            {
                obr = segment;
                break;
            }
        }

        if (obr is null)
        {
            return null;
        }

        string meanText = obr.GetField(18);
        string standardDeviationText = obr.GetField(19);
        string resultText = obr.GetField(20);

        return new QualityControlResult
        {
            TestCode = obr.GetField(2),
            TestName = obr.GetField(3),
            ControlTimeText = obr.GetField(6),
            ControlName = obr.GetField(13),
            Lot = obr.GetField(14),
            ExpirationText = obr.GetField(15),
            Level = obr.GetField(17),
            MeanText = meanText,
            Mean = DeviceNumber.ParseOrNull(meanText),
            StandardDeviationText = standardDeviationText,
            StandardDeviation = DeviceNumber.ParseOrNull(standardDeviationText),
            ResultText = resultText,
            Result = DeviceNumber.ParseOrNull(resultText),
            Unit = obr.GetField(21),
        };
    }
}
