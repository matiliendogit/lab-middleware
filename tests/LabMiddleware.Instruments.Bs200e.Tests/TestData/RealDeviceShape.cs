namespace LabMiddleware.Instruments.Bs200e.Tests.TestData;

/// <summary>
/// Forma de un mensaje de paciente del equipo real: qué segmentos trae y cuántos separadores
/// '|' tiene cada uno. Medido en los mensajes del anexo A (tests/mocks/README.md).
/// Los mocks tienen que respetarla para que las pruebas valgan con el equipo (R38).
/// </summary>
internal static class RealDeviceShape
{
    /// <summary>Un mensaje de paciente trae estos segmentos, en este orden, con un solo OBX.</summary>
    public static readonly string[] PatientSegmentNames = ["MSH", "PID", "OBR", "OBX"];

    public static readonly IReadOnlyDictionary<string, int> FieldSeparatorsBySegment = new Dictionary<string, int>
    {
        ["MSH"] = 20,
        ["PID"] = 31,
        ["OBR"] = 48,
        ["OBX"] = 18,
    };
}
