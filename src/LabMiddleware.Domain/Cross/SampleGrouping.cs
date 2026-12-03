namespace LabMiddleware.Domain.Cross;

/// <summary>
/// Qué identifica a una muestra del equipo (R21): equipo, número de muestra (OBR-3), hora de la muestra (OBR-7)
/// y lo tipeado en "Pacient" (PID-5), todos exactos.
/// </summary>
public sealed record SampleKey(int DeviceId, string SampleNumber, string SampleTimeText, string IdentificationText);

/// <summary>Reglas de agrupación de resultados en muestras (R21; doc 06 §2).</summary>
public static class SampleGrouping
{
    // OBR-7 empieza con la fecha (AAAAMMDD): el número de muestra puede volver a empezar otro día (P3).
    private const int DatePartLength = 8;

    /// <summary>
    /// R21: el mismo número de muestra, el mismo día, con otra hora u otro PID-5 no se agrupa solo: es otra muestra y
    /// va a revisión. Otro día no cuenta, porque el número de muestra puede reiniciarse (P3).
    /// </summary>
    /// <param name="otherSamplesWithSameNumber">Las muestras que ya existen con el mismo equipo y número.</param>
    public static bool IsInconsistent(SampleKey newSample, IReadOnlyList<SampleKey> otherSamplesWithSameNumber)
    {
        foreach (SampleKey other in otherSamplesWithSameNumber)
        {
            bool sameDay = DatePart(other.SampleTimeText) == DatePart(newSample.SampleTimeText);
            bool differs = other != newSample;
            if (sameDay && differs)
            {
                return true;
            }
        }

        return false;
    }

    private static string DatePart(string sampleTimeText)
    {
        return sampleTimeText.Length >= DatePartLength ? sampleTimeText[..DatePartLength] : sampleTimeText;
    }
}
