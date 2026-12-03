using System.Globalization;
using LabMiddleware.Application.Ingestion;
using LabMiddleware.Instruments.Bs200e.Acknowledgement;
using LabMiddleware.Instruments.Bs200e.Ingestion;
using LabMiddleware.Instruments.Bs200e.Journal;
using LabMiddleware.Instruments.Bs200e.Tests.TestData;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// De un registro del diario a lo que se guarda en la base (doc 04 §5). Cada prueba corre con cultura
/// invariante y con es-AR (R24).
/// </summary>
[TestFixture("")]
[TestFixture("es-AR")]
public class Bs200eRecordConverterTests
{
    private const string JournalFilePath = @"C:\LabMiddleware\diario\BS-200E\2026-12-02.jsonl";
    private const long JournalOffset = 1234;

    private static readonly DateTimeOffset ReceivedAt = new(2026, 12, 2, 10, 0, 0, TimeSpan.FromHours(-3));
    private static readonly byte[] SomeAck = BaseDocumentMessages.AckForMessage1;

    private readonly CultureInfo _cultureForThisFixture;
    private CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public Bs200eRecordConverterTests(string cultureName)
    {
        _cultureForThisFixture = CultureInfo.GetCultureInfo(cultureName);
    }

    [SetUp]
    public void UseCultureOfThisFixture()
    {
        _originalCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = _cultureForThisFixture;
    }

    [TearDown]
    public void RestoreOriginalCulture()
    {
        CultureInfo.CurrentCulture = _originalCulture;
    }

    [Test]
    public void Convert_PatientMessage_KeepsBytesAckAndJournalPosition()
    {
        byte[] message = FirstMessageOf("01_167541_rutina.bin");

        ReceivedMessage converted = Bs200eRecordConverter.ToReceivedMessage(Entry(message, SomeAck));

        Assert.Multiple(() =>
        {
            Assert.That(converted.Bytes, Is.EqualTo(message));
            Assert.That(converted.Ack, Is.EqualTo(SomeAck));
            Assert.That(converted.JournalFile, Is.EqualTo("2026-12-02.jsonl"));
            Assert.That(converted.JournalOffset, Is.EqualTo(JournalOffset));
            Assert.That(converted.RecordKind, Is.EqualTo("Message"));
        });
    }

    [Test]
    public void Convert_RoutineMock_ReadsTheHeaderAndTheProtocol()
    {
        ReceivedMessage converted = Bs200eRecordConverter.ToReceivedMessage(Entry(FirstMessageOf("01_167541_rutina.bin"), SomeAck));

        Assert.Multiple(() =>
        {
            Assert.That(converted.ParseStatus, Is.EqualTo(ParseStatus.Ok));
            Assert.That(converted.MessageType, Is.EqualTo("ORU^R01"));
            Assert.That(converted.MessageControlId, Is.EqualTo("1"));
            Assert.That(converted.ResultType, Is.EqualTo("0"));
            Assert.That(converted.PatientResults.Single().Result.TestCode, Is.EqualTo("412"));
            Assert.That(converted.PatientResults.Single().Identification.Protocols, Is.EqualTo(new[] { "167541" }));
        });
    }

    [Test]
    public void Convert_DilutionMock_ProposesTheFactor()
    {
        ReceivedMessage converted = Bs200eRecordConverter.ToReceivedMessage(Entry(FirstMessageOf("03_167541_dilucion.bin"), SomeAck));

        Assert.That(converted.PatientResults.Single().Identification.ProposedDilutionFactor, Is.EqualTo(5));
    }

    [Test]
    public void Convert_SeveralProtocolsMock_ReadsBothProtocols()
    {
        ReceivedMessage converted = Bs200eRecordConverter.ToReceivedMessage(Entry(FirstMessageOf("05_varios_protocolos.bin"), SomeAck));

        Assert.That(converted.PatientResults.Single().Identification.Protocols, Is.EqualTo(new[] { "167604", "167605" }));
    }

    [Test]
    public void Convert_PatientMessage_ComputesTheClockOffsetInSeconds()
    {
        // R28: llegada (host) menos MSH-7 (equipo). 22,5 s, parecido a lo observado el 28/11.
        byte[] message = FirstMessageOf("01_167541_rutina.bin");
        DateTime deviceTime = ReadDeviceTime(message);
        var receivedAt = new DateTimeOffset(deviceTime.AddSeconds(22.5), TimeSpan.FromHours(-3));

        ReceivedMessage converted = Bs200eRecordConverter.ToReceivedMessage(Entry(message, SomeAck, receivedAt));

        Assert.That(converted.ClockOffsetSeconds, Is.EqualTo(22.5m));
    }

    [Test]
    public void Convert_QualityControl_GoesAsControlWithoutPatientResults()
    {
        ReceivedMessage converted = Bs200eRecordConverter.ToReceivedMessage(Entry(BaseDocumentMessages.ControlMessage, SomeAck));

        Assert.Multiple(() =>
        {
            Assert.That(converted.ParseStatus, Is.EqualTo(ParseStatus.Ok));
            Assert.That(converted.QualityControl?.TestCode, Is.EqualTo("86"));
            Assert.That(converted.PatientResults, Is.Empty);
        });
    }

    [Test]
    public void Convert_MessageThatIsNotOruR01_IsAnErrorWithItsHeader()
    {
        byte[] message = MessageEditor.WithField(FirstMessageOf("01_167541_rutina.bin"), "MSH", 9, "ADT^A01");

        ReceivedMessage converted = Bs200eRecordConverter.ToReceivedMessage(Entry(message, ack: null));

        Assert.Multiple(() =>
        {
            Assert.That(converted.ParseStatus, Is.EqualTo(ParseStatus.Error));
            Assert.That(converted.ParseError, Is.EqualTo("NotAResultMessage"));
            Assert.That(converted.MessageType, Is.EqualTo("ADT^A01"));
            Assert.That(converted.Ack, Is.Null);
        });
    }

    [Test]
    public void Convert_Fragment_IsNotApplicableAndKeepsItsKind()
    {
        JournalEntry fragment = Entry([0x41, 0x42, 0x43], ack: null);
        fragment = fragment with { Record = fragment.Record with { Kind = JournalRecordKind.OutsideFrame } };

        ReceivedMessage converted = Bs200eRecordConverter.ToReceivedMessage(fragment);

        Assert.Multiple(() =>
        {
            Assert.That(converted.ParseStatus, Is.EqualTo(ParseStatus.NotApplicable));
            Assert.That(converted.RecordKind, Is.EqualTo("OutsideFrame"));
            Assert.That(converted.MessageType, Is.Null);
        });
    }

    [Test]
    public void Convert_MessageWithNullByte_IsAnErrorAndKeepsTheBytes()
    {
        // PostgreSQL no guarda 0x00 en un texto: el mensaje no se interpreta, pero los bytes se guardan igual.
        byte[] message = FirstMessageOf("01_167541_rutina.bin");
        message[20] = 0x00;

        ReceivedMessage converted = Bs200eRecordConverter.ToReceivedMessage(Entry(message, SomeAck));

        Assert.Multiple(() =>
        {
            Assert.That(converted.ParseStatus, Is.EqualTo(ParseStatus.Error));
            Assert.That(converted.ParseError, Is.EqualTo(Bs200eRecordConverter.NullByteError));
            Assert.That(converted.PatientResults, Is.Empty);
            Assert.That(converted.Bytes, Is.EqualTo(message));
        });
    }

    private static JournalEntry Entry(byte[] bytes, byte[]? ack, DateTimeOffset? receivedAt = null)
    {
        var record = new JournalRecord(
            receivedAt ?? ReceivedAt, Guid.NewGuid(), "127.0.0.1", 50123, JournalRecordKind.Message, bytes, ack);
        return new JournalEntry(new JournalPosition(JournalFilePath, JournalOffset), record);
    }

    private static byte[] FirstMessageOf(string mockFile)
    {
        return FramedMessageReader.SplitIntoMessages(TestPaths.ReadMock(mockFile))[0];
    }

    private static DateTime ReadDeviceTime(byte[] message)
    {
        MshHeader.TryRead(message, out MshHeader? header);
        return DateTime.ParseExact(header!.DeviceTimestampText, "yyyyMMddHHmmss", CultureInfo.InvariantCulture);
    }
}
