namespace LabMiddleware.Scenarios.Tests;

/// <summary>Los mensajes y protocolos que arman varios escenarios a partir de los mocks.</summary>
internal static class ScenarioMessages
{
    public const string LipidsProtocolNumber = "167700";

    /// <summary>En el mock 01: 1 GLU, 2 UREA, 3 CREA, 4 GOT, 5 GPT, 6 FAL, 7 BT, 8 BD, 9 BI, 10 COL, 11 TG, 12 GGT.</summary>
    public const int RoutineMessageCount = 12;

    public const int UreaMessageIndex = 1;

    /// <summary>Un protocolo inventado con TG, LDL, albúmina y calcio corregido.</summary>
    public static MockProtocol LipidsProtocol { get; } = ExampleProtocols.Gimenez167662 with
    {
        Number = LipidsProtocolNumber,
        Patient = "PEREZ JUAN",
        Studies =
        [
            new MockStudy("876", "TRIGLICERIDOS"),
            new MockStudy("1040", "LDL"),
            new MockStudy("015", "ALB"),
            new MockStudy("1331", "Ca corregido"),
        ],
    };

    public static byte[] RoutineMock()
    {
        return TestPaths.ReadMock("01_167541_rutina.bin");
    }

    public static List<byte[]> RoutineMockMessages()
    {
        return FramedMessageReader.SplitIntoMessages(RoutineMock());
    }

    /// <summary>Un mensaje del mock 01 con otra prueba, para el protocolo de lípidos y en la misma muestra.</summary>
    public static byte[] LipidsMessage(string testCode, string testName, string value, string unit)
    {
        byte[] message = RoutineMockMessages()[UreaMessageIndex];
        message = MessageEditor.WithField(message, "PID", 5, LipidsProtocolNumber);
        message = MessageEditor.WithField(message, "OBR", 2, LipidsProtocolNumber);
        message = MessageEditor.WithField(message, "OBX", 3, testCode);
        message = MessageEditor.WithField(message, "OBX", 4, testName);
        message = MessageEditor.WithField(message, "OBX", 5, value);
        message = MessageEditor.WithField(message, "OBX", 6, unit);
        message = MessageEditor.WithField(message, "OBX", 13, value);
        return message;
    }

    /// <summary>
    /// Los primeros mensajes del mock 01 como otra muestra del equipo (OBR-3 = 22) con <c>167541 DIL 1/5</c>: la muestra
    /// diluida de doc 06 §6.2.
    /// </summary>
    public static List<byte[]> DilutedSampleMessages(int count)
    {
        var messages = new List<byte[]>();
        foreach (byte[] message in RoutineMockMessages().Take(count))
        {
            byte[] diluted = MessageEditor.WithField(message, "PID", 5, "167541 DIL 1/5");
            diluted = MessageEditor.WithField(diluted, "OBR", 3, "22");
            messages.Add(diluted);
        }

        return messages;
    }
}
