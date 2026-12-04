using LabMiddleware.Application.Results;

namespace LabMiddleware.Instruments.Bs200e.Parsing;

/// <summary>
/// Lee un mensaje de paciente (MSH-16 = 0) según la tabla de la base §6: PID, OBR y uno o más OBX.
/// </summary>
internal static class PatientResultReader
{
    private const string ValueTypeNumeric = "NM";
    private const string ValueTypeText = "ST";
    private const string UrgentYes = "Y";
    private const string UrgentNo = "N";

    /// <summary>
    /// Arma un resultado por cada OBX, con los datos de muestra de PID y OBR.
    /// Si falta PID u OBR, sus campos quedan vacíos (R7).
    /// </summary>
    public static List<PatientResult> ReadResults(IReadOnlyList<Hl7Segment> segments, char fieldSeparator, bool messageTimeIsValid)
    {
        Hl7Segment pid = FindFirst(segments, "PID", fieldSeparator);
        Hl7Segment obr = FindFirst(segments, "OBR", fieldSeparator);

        var results = new List<PatientResult>();
        foreach (Hl7Segment segment in segments)
        {
            if (segment.Name == "OBX")
            {
                results.Add(ReadResult(pid, obr, segment, messageTimeIsValid));
            }
        }

        return results;
    }

    private static PatientResult ReadResult(Hl7Segment pid, Hl7Segment obr, Hl7Segment obx, bool messageTimeIsValid)
    {
        var issues = new List<ParseIssue>();
        if (!messageTimeIsValid)
        {
            issues.Add(ParseIssue.InvalidMessageTime);
        }

        string sampleTimeText = obr.GetField(7);
        DateTime? sampleTime = ReadSampleTime(sampleTimeText, issues);
        bool isUrgent = ReadIsUrgent(obr.GetField(5), issues);

        string valueType = obx.GetField(2);
        string valueText = obx.GetField(5);
        decimal? valueDecimal = ReadValue(valueType, valueText, issues);

        return new PatientResult
        {
            SampleIdentificationText = pid.GetField(5),
            BarcodeText = obr.GetField(2),
            SampleNumber = obr.GetField(3),
            IsUrgent = isUrgent,
            SampleTimeText = sampleTimeText,
            SampleTime = sampleTime,
            SampleType = obr.GetField(15),
            ValueType = valueType,
            TestCode = obx.GetField(3),
            TestName = obx.GetField(4),
            ValueText = valueText,
            ValueDecimal = valueDecimal,
            Unit = obx.GetField(6),
            ReferenceRange = obx.GetField(7),
            Flag = obx.GetField(8),
            ResultStatus = obx.GetField(11),
            OriginalResultText = obx.GetField(13),
            ResultTimeText = obx.GetField(14),

            // D33: todavía no se sabe qué manda el equipo cuando diluye solo (P-D2, se ve en H14).
            AutomaticDilution = AutomaticDilution.Unknown,
            Issues = issues,
        };
    }

    /// <summary>
    /// Doc 04 §4.2: NM se convierte a decimal; si no se puede, queda como texto y va a revisión.
    /// ST es texto (R26). Cualquier otro tipo, también a revisión.
    /// </summary>
    private static decimal? ReadValue(string valueType, string valueText, List<ParseIssue> issues)
    {
        if (valueType == ValueTypeNumeric)
        {
            decimal? value = DeviceNumber.ParseOrNull(valueText);
            if (value is null)
            {
                issues.Add(ParseIssue.ValueNotNumeric);
            }

            return value;
        }

        if (valueType != ValueTypeText)
        {
            issues.Add(ParseIssue.UnknownValueType);
        }

        return null;
    }

    /// <summary>Y es urgente; N o vacío, no. Otro valor no se adivina: no urgente y a revisión.</summary>
    private static bool ReadIsUrgent(string text, List<ParseIssue> issues)
    {
        if (text == UrgentYes)
        {
            return true;
        }

        if (text != UrgentNo && text.Length > 0)
        {
            issues.Add(ParseIssue.UnexpectedUrgentValue);
        }

        return false;
    }

    /// <summary>Vacía queda null sin problema (R7); con algo que no es una hora, null y a revisión.</summary>
    private static DateTime? ReadSampleTime(string text, List<ParseIssue> issues)
    {
        if (text.Length == 0)
        {
            return null;
        }

        if (DeviceTime.TryParse(text, out DateTime time))
        {
            return time;
        }

        issues.Add(ParseIssue.InvalidSampleTime);
        return null;
    }

    private static Hl7Segment FindFirst(IReadOnlyList<Hl7Segment> segments, string name, char fieldSeparator)
    {
        foreach (Hl7Segment segment in segments)
        {
            if (segment.Name == name)
            {
                return segment;
            }
        }

        return Hl7Segment.Missing(fieldSeparator);
    }
}
