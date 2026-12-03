using LabMiddleware.Application.Ingestion;
using LabMiddleware.Application.Results;
using LabMiddleware.Domain.Samples;
using LabMiddleware.Instruments.Bs200e.Acknowledgement;
using LabMiddleware.Instruments.Bs200e.Journal;
using LabMiddleware.Instruments.Bs200e.Parsing;
using LabMiddleware.Instruments.Bs200e.Receiving;

namespace LabMiddleware.Instruments.Bs200e.Ingestion;

/// <summary>
/// Convierte un registro del diario del BS-200E en lo que se guarda en la base (doc 04 §5): los bytes y el ACK
/// tal como están, más lo que sale de interpretarlo. Nunca falla por un dato raro: lo que no entiende lo marca.
/// </summary>
public static class Bs200eRecordConverter
{
    // PostgreSQL no acepta este carácter en un texto. Los bytes exactos se guardan igual, aparte (R8).
    private const byte NullByte = 0x00;

    public const string NullByteError = "El mensaje tiene bytes 0x00: no se interpretó. Los bytes quedan guardados.";

    /// <summary>Solo para mensajes y pedazos; los eventos de conexión van por otro lado.</summary>
    public static ReceivedMessage ToReceivedMessage(JournalEntry entry)
    {
        JournalRecord record = entry.Record;
        ReceivedMessage message = NewMessage(entry);

        if (record.Kind != JournalRecordKind.Message)
        {
            return message;
        }

        if (Array.IndexOf(record.Bytes, NullByte) >= 0)
        {
            return message with { ParseStatus = ParseStatus.Error, ParseError = NullByteError };
        }

        ParsedMessage parsed = Bs200eMessageParser.Parse(record.Bytes);
        switch (parsed)
        {
            case PatientResultMessage patient:
                return FromPatientMessage(message, patient);
            case QualityControlMessage control:
                return FromQualityControlMessage(message, control);
            case UninterpretableMessage uninterpretable:
                return FromUninterpretableMessage(message, uninterpretable);
            default:
                throw new InvalidOperationException($"Tipo de mensaje interpretado desconocido: {parsed.GetType().Name}.");
        }
    }

    /// <summary>Un registro sin interpretar todavía: así queda un pedazo (no hay nada que interpretar).</summary>
    private static ReceivedMessage NewMessage(JournalEntry entry)
    {
        JournalRecord record = entry.Record;

        return new ReceivedMessage
        {
            DeviceName = Bs200eTcpReceiver.DeviceName,
            ConnectionId = record.ConnectionId,
            RemoteAddress = record.RemoteAddress,
            RemotePort = record.RemotePort,

            // Solo el nombre del archivo: la carpeta depende de la PC (D29).
            JournalFile = Path.GetFileName(entry.Position.FilePath),
            JournalOffset = entry.Position.Offset,
            ReceivedAt = record.ReceivedAt,
            RecordKind = record.Kind.ToString(),
            Bytes = record.Bytes,
            Ack = record.Ack,
            MessageType = null,
            MessageControlId = null,
            DeviceTimeText = null,
            ResultType = null,
            ParseStatus = ParseStatus.NotApplicable,
            ParseError = null,
            ClockOffsetSeconds = null,
            PatientResults = [],
            QualityControl = null,
        };
    }

    private static ReceivedMessage FromPatientMessage(ReceivedMessage message, PatientResultMessage patient)
    {
        var results = new List<ReceivedPatientResult>();
        foreach (PatientResult result in patient.Results)
        {
            // Doc 04 §4.1: el adaptador entrega PID-5 tal como llegó; la convención del laboratorio la lee el dominio.
            SampleIdentification identification = ProtocolNumberParser.Parse(result.SampleIdentificationText);
            results.Add(new ReceivedPatientResult(result, identification));
        }

        return WithHeader(message, patient.Header) with
        {
            ParseStatus = ParseStatus.Ok,
            ClockOffsetSeconds = ClockOffsetSeconds(message.ReceivedAt, patient.MessageTime),
            PatientResults = results,
        };
    }

    private static ReceivedMessage FromQualityControlMessage(ReceivedMessage message, QualityControlMessage control)
    {
        return WithHeader(message, control.Header) with
        {
            ParseStatus = ParseStatus.Ok,
            QualityControl = control.Control,
        };
    }

    private static ReceivedMessage FromUninterpretableMessage(ReceivedMessage message, UninterpretableMessage uninterpretable)
    {
        ReceivedMessage withError = message with
        {
            ParseStatus = ParseStatus.Error,
            ParseError = uninterpretable.Reason.ToString(),
        };

        if (uninterpretable.Header is null)
        {
            return withError;
        }

        return WithHeader(withError, uninterpretable.Header);
    }

    private static ReceivedMessage WithHeader(ReceivedMessage message, MshHeader header)
    {
        return message with
        {
            MessageType = header.MessageType,
            MessageControlId = header.MessageControlId,
            DeviceTimeText = header.DeviceTimestampText,
            ResultType = header.ResultType,
        };
    }

    /// <summary>
    /// R28: llegada (reloj del host) menos MSH-7 (reloj del equipo, sin zona), en segundos.
    /// Se calcula con ticks para que sea un decimal exacto.
    /// </summary>
    private static decimal? ClockOffsetSeconds(DateTimeOffset receivedAt, DateTime? deviceTime)
    {
        if (deviceTime is null)
        {
            return null;
        }

        TimeSpan offset = receivedAt.DateTime - deviceTime.Value;
        return (decimal)offset.Ticks / TimeSpan.TicksPerSecond;
    }
}
