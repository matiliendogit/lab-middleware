using System.Security.Cryptography;
using LabMiddleware.Application.Ingestion;
using LabMiddleware.Application.Results;
using LabMiddleware.Persistence.Entities;

namespace LabMiddleware.Persistence;

/// <summary>Pasa un <see cref="ReceivedMessage"/> a las filas de la capa inmutable. No decide nada: solo copia.</summary>
internal static class RawMessageMapper
{
    public static RawMessage ToEntity(ReceivedMessage message, int deviceId)
    {
        var entity = new RawMessage
        {
            DeviceId = deviceId,
            ConnectionId = message.ConnectionId,
            JournalFile = message.JournalFile,
            JournalOffset = message.JournalOffset,

            // Npgsql solo guarda horas con zona en UTC; el instante es el mismo.
            ReceivedAt = message.ReceivedAt.ToUniversalTime(),
            RecordKind = message.RecordKind,
            Bytes = message.Bytes,
            Sha256 = SHA256.HashData(message.Bytes),
            AckBytes = message.Ack,
            MessageType = message.MessageType,
            MessageControlId = message.MessageControlId,
            DeviceTimeText = message.DeviceTimeText,
            ResultType = message.ResultType,
            ParseStatus = message.ParseStatus,
            ParseError = message.ParseError,
        };

        foreach (ReceivedPatientResult patientResult in message.PatientResults)
        {
            entity.Results.Add(ToResultEntity(patientResult, deviceId, message.ClockOffsetSeconds));
        }

        if (message.QualityControl is not null)
        {
            entity.QualityControl = ToQualityControlEntity(message.QualityControl, deviceId);
        }

        return entity;
    }

    private static ReceivedResult ToResultEntity(ReceivedPatientResult patientResult, int deviceId, decimal? clockOffsetSeconds)
    {
        PatientResult result = patientResult.Result;
        string[] protocols = [.. patientResult.Identification.Protocols];

        return new ReceivedResult
        {
            DeviceId = deviceId,
            SampleIdentificationText = result.SampleIdentificationText,
            ProtocolNumber = protocols.Length > 0 ? protocols[0] : null,
            ProtocolCandidates = protocols,
            DilutionText = patientResult.Identification.DilutionText,
            ProposedDilutionFactor = patientResult.Identification.ProposedDilutionFactor,
            ExtraText = patientResult.Identification.ExtraText,
            SampleIdentificationIssues = ToTexts(patientResult.Identification.Issues),
            BarcodeText = result.BarcodeText,
            SampleNumber = result.SampleNumber,
            IsUrgent = result.IsUrgent,
            SampleTimeText = result.SampleTimeText,
            SampleType = result.SampleType,
            ValueType = result.ValueType,
            TestCode = result.TestCode,
            TestName = result.TestName,
            ValueText = result.ValueText,
            ValueDecimal = result.ValueDecimal,
            Unit = result.Unit,
            ReferenceRange = result.ReferenceRange,
            Flag = result.Flag,
            ResultStatus = result.ResultStatus,
            OriginalResultText = result.OriginalResultText,
            ResultTimeText = result.ResultTimeText,
            AutomaticDilution = result.AutomaticDilution,
            ClockOffsetSeconds = clockOffsetSeconds,
            ParseIssues = ToTexts(result.Issues),
        };
    }

    private static ReceivedQualityControl ToQualityControlEntity(QualityControlResult control, int deviceId)
    {
        return new ReceivedQualityControl
        {
            DeviceId = deviceId,
            TestCode = control.TestCode,
            TestName = control.TestName,
            ControlTimeText = control.ControlTimeText,
            ControlName = control.ControlName,
            Lot = control.Lot,
            ExpirationText = control.ExpirationText,
            Level = control.Level,
            MeanText = control.MeanText,
            Mean = control.Mean,
            StandardDeviationText = control.StandardDeviationText,
            StandardDeviation = control.StandardDeviation,
            ResultText = control.ResultText,
            Result = control.Result,
            Unit = control.Unit,
        };
    }

    /// <summary>Los problemas se guardan por nombre (ValueNotNumeric), que se entiende al leer la base.</summary>
    private static string[] ToTexts<TIssue>(IReadOnlyList<TIssue> issues)
        where TIssue : struct, Enum
    {
        var texts = new string[issues.Count];
        for (int index = 0; index < issues.Count; index++)
        {
            texts[index] = issues[index].ToString();
        }

        return texts;
    }
}
