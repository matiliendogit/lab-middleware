using LabMiddleware.Application.Ingestion;
using LabMiddleware.Application.Results;
using LabMiddleware.Domain.Samples;

namespace LabMiddleware.Persistence.Tests.TestData;

/// <summary>Mensajes sintéticos para guardar. Ningún dato es real (regla 11 de CLAUDE.md).</summary>
internal static class SampleMessages
{
    public const string DeviceName = "BS-200E";
    public const string JournalFile = "2026-12-03.jsonl";
    public const string RemoteAddress = "127.0.0.1";
    public const int RemotePort = 49152;

    /// <summary>Hora del host con la zona de Argentina, para probar que el instante no cambia al guardarse en UTC.</summary>
    public static readonly DateTimeOffset ReceivedAt = new(2026, 12, 3, 10, 15, 30, 123, TimeSpan.FromHours(-3));

    /// <summary>Bytes con el marco y con valores que un texto no guardaría igual (0x00, 0xFF): tienen que volver idénticos.</summary>
    public static readonly byte[] MessageBytes = [0x0B, (byte)'M', (byte)'S', (byte)'H', 0x00, 0xFF, 0xD1, 0x1C, 0x0D];

    public static readonly byte[] AckBytes = [0x0B, (byte)'M', (byte)'S', (byte)'A', 0x1C, 0x0D];

    public static ReceivedMessage PatientMessage(Guid connectionId, long journalOffset = 0, string journalFile = JournalFile)
    {
        return NewMessage(connectionId, journalOffset, journalFile) with
        {
            ResultType = "0",
            PatientResults = [new ReceivedPatientResult(NewPatientResult(), ProtocolNumberParser.Parse("167541 DIL 1/5"))],
        };
    }

    public static ReceivedMessage QualityControlMessage(Guid connectionId, long journalOffset = 0)
    {
        return NewMessage(connectionId, journalOffset, JournalFile) with
        {
            ResultType = "2",
            QualityControl = NewQualityControl(),
        };
    }

    /// <summary>Un pedazo fuera de marco: sin encabezado, sin ACK y sin nada que interpretar.</summary>
    public static ReceivedMessage Fragment(Guid connectionId, long journalOffset = 0)
    {
        return NewMessage(connectionId, journalOffset, JournalFile) with
        {
            RecordKind = "OutsideFrame",
            Ack = null,
            MessageType = null,
            MessageControlId = null,
            DeviceTimeText = null,
            ParseStatus = ParseStatus.NotApplicable,
            ClockOffsetSeconds = null,
        };
    }

    public static ConnectionEvent Opened(Guid connectionId, DateTimeOffset at)
    {
        return new ConnectionEvent(DeviceName, connectionId, RemoteAddress, RemotePort, at, CloseReason: null);
    }

    public static ConnectionEvent Closed(Guid connectionId, DateTimeOffset at, string reason)
    {
        return new ConnectionEvent(DeviceName, connectionId, RemoteAddress, RemotePort, at, reason);
    }

    private static ReceivedMessage NewMessage(Guid connectionId, long journalOffset, string journalFile)
    {
        return new ReceivedMessage
        {
            DeviceName = DeviceName,
            ConnectionId = connectionId,
            RemoteAddress = RemoteAddress,
            RemotePort = RemotePort,
            JournalFile = journalFile,
            JournalOffset = journalOffset,
            ReceivedAt = ReceivedAt,
            RecordKind = "Message",
            Bytes = MessageBytes,
            Ack = AckBytes,
            MessageType = "ORU^R01",
            MessageControlId = "7",
            DeviceTimeText = "20261203101508",
            ResultType = null,
            ParseStatus = ParseStatus.Ok,
            ParseError = null,
            ClockOffsetSeconds = 22.123m,
            PatientResults = [],
            QualityControl = null,
        };
    }

    private static PatientResult NewPatientResult()
    {
        return new PatientResult
        {
            SampleIdentificationText = "167541 DIL 1/5",
            BarcodeText = string.Empty,
            SampleNumber = "12",
            IsUrgent = false,
            SampleTimeText = "20261203100000",
            SampleTime = new DateTime(2026, 12, 3, 10, 0, 0),
            SampleType = "Suero",
            ValueType = "NM",
            TestCode = "015",
            TestName = "ALB",
            ValueText = "0.85",
            ValueDecimal = 0.85m,
            Unit = "g/dL",
            ReferenceRange = "-",
            Flag = string.Empty,
            ResultStatus = "F",
            OriginalResultText = string.Empty,
            ResultTimeText = "20261203100000",
            AutomaticDilution = AutomaticDilution.Unknown,
            Issues = [ParseIssue.InvalidSampleTime],
        };
    }

    private static QualityControlResult NewQualityControl()
    {
        return new QualityControlResult
        {
            TestCode = "86",
            TestName = "ALB",
            ControlTimeText = "20261203080000",
            ControlName = "Control N",
            Lot = "L123",
            ExpirationText = "20271231",
            Level = "1",
            MeanText = "4.1",
            Mean = 4.1m,
            StandardDeviationText = "0.2",
            StandardDeviation = 0.2m,
            ResultText = "4.05",
            Result = 4.05m,
            Unit = "g/dL",
        };
    }
}
