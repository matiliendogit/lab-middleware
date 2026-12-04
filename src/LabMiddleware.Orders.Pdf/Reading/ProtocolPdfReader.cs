using System.Globalization;
using System.Text.RegularExpressions;
using LabMiddleware.Application.Orders;
using UglyToad.PdfPig;

namespace LabMiddleware.Orders.Pdf.Reading;

/// <summary>Cuántos dígitos puede tener un número de protocolo (doc 05 §4). Hoy son 6; se deja margen.</summary>
public sealed record ProtocolNumberLength(int MinDigits, int MaxDigits)
{
    public static ProtocolNumberLength Default { get; } = new(4, 8);
}

/// <summary>Lo que salió de leer un PDF: el pedido si se aceptó, o los motivos del rechazo.</summary>
/// <param name="Order">El pedido; null si se rechazó.</param>
/// <param name="ErrorDetail">Si no se pudo abrir el PDF, el mensaje de la biblioteca, para el registro técnico.</param>
public sealed record ProtocolPdfReadResult(
    ProtocolOrder? Order,
    IReadOnlyList<PdfRejectionReason> RejectionReasons,
    IReadOnlyList<PdfWarning> Warnings,
    string? ErrorDetail)
{
    public bool IsAccepted => RejectionReasons.Count == 0;
}

/// <summary>
/// Lee un PDF de protocolo del LIS (doc 05): encabezado por rótulos, renglón libre y lista de estudios, con
/// validación estricta. Nunca lanza por un PDF raro: lo rechaza con su motivo.
/// </summary>
public static partial class ProtocolPdfReader
{
    // Día y mes con uno o dos dígitos: la hora del mismo encabezado viene sin cero adelante (7:23AM), así que
    // la fecha podría venir igual (1/12/2026). "d/M/yyyy" acepta 1/12/2026 y también 01/12/2026.
    private const string DateFormat = "d/M/yyyy";

    /// <param name="pdf">Los bytes del PDF, los mismos que se copiaron (doc 05 §3).</param>
    /// <param name="fileName">Nombre del archivo, solo para avisar si trae otro número (doc 05 §1).</param>
    /// <param name="today">Hoy según el reloj del host, para rechazar una fecha futura.</param>
    public static ProtocolPdfReadResult Read(byte[] pdf, string fileName, DateOnly today, ProtocolNumberLength numberLength)
    {
        List<PdfLine> lines;
        int pageCount;
        try
        {
            using PdfDocument document = PdfDocument.Open(pdf);
            pageCount = document.NumberOfPages;
            lines = PdfLineReader.ReadLines(document);
        }
        catch (Exception exception)
        {
            // Un PDF dañado o a medio copiar puede fallar de muchas formas dentro de PdfPig. No se traga:
            // queda rechazado con el mensaje, y el archivo y su copia quedan para revisión.
            return Rejected([PdfRejectionReason.Unreadable], [], exception.Message);
        }

        return ReadLines(lines, pageCount, fileName, today, numberLength);
    }

    private static ProtocolPdfReadResult ReadLines(
        List<PdfLine> lines, int pageCount, string fileName, DateOnly today, ProtocolNumberLength numberLength)
    {
        int firstSeparator = lines.FindIndex(StudyListReader.IsSeparator);
        List<PdfLine> headerLines = firstSeparator < 0 ? lines : lines[..firstSeparator];
        List<PdfLine> studyLines = firstSeparator < 0 ? [] : lines[(firstSeparator + 1)..];

        ProtocolHeader header = ProtocolHeaderReader.Read(headerLines);
        StudyList studies = StudyListReader.Read(studyLines);

        var reasons = new List<PdfRejectionReason>();
        string number = ValidateProtocolNumber(header.Get(HeaderField.ProtocolNumber), numberLength, reasons);
        DateOnly? date = ValidateDate(header.Get(HeaderField.Date), today, reasons);
        string patient = header.Get(HeaderField.Patient);
        if (patient.Length == 0)
        {
            reasons.Add(PdfRejectionReason.MissingPatient);
        }

        if (studies.Practices.Count == 0)
        {
            reasons.Add(PdfRejectionReason.NoStudies);
        }

        List<PdfWarning> warnings = FindWarnings(pageCount, studies, fileName, number);
        if (reasons.Count > 0 || date is null)
        {
            return Rejected(reasons, warnings, errorDetail: null);
        }

        var order = new ProtocolOrder(
            number,
            date.Value,
            header.Get(HeaderField.Time),
            new OrderPatient(patient, header.Get(HeaderField.Age), header.Get(HeaderField.Physician), header.Get(HeaderField.HealthInsurance)),
            header.FreeTextLines,
            studies.Practices);

        return new ProtocolPdfReadResult(order, [], warnings, ErrorDetail: null);
    }

    /// <summary>Solo dígitos y del largo configurado (doc 05 §4). Devuelve el número, o vacío si no sirve.</summary>
    private static string ValidateProtocolNumber(string text, ProtocolNumberLength numberLength, List<PdfRejectionReason> reasons)
    {
        if (text.Length == 0)
        {
            reasons.Add(PdfRejectionReason.MissingProtocolNumber);
            return string.Empty;
        }

        bool onlyDigits = text.All(char.IsAsciiDigit);
        bool lengthIsValid = text.Length >= numberLength.MinDigits && text.Length <= numberLength.MaxDigits;
        if (!onlyDigits || !lengthIsValid)
        {
            reasons.Add(PdfRejectionReason.InvalidProtocolNumber);
            return string.Empty;
        }

        return text;
    }

    /// <summary>Día/mes/año válida y no futura (doc 05 §4). Devuelve null si no sirve.</summary>
    private static DateOnly? ValidateDate(string text, DateOnly today, List<PdfRejectionReason> reasons)
    {
        if (text.Length == 0)
        {
            reasons.Add(PdfRejectionReason.MissingDate);
            return null;
        }

        bool isDate = DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date);
        if (!isDate)
        {
            reasons.Add(PdfRejectionReason.InvalidDate);
            return null;
        }

        if (date > today)
        {
            reasons.Add(PdfRejectionReason.FutureDate);
            return null;
        }

        return date;
    }

    private static List<PdfWarning> FindWarnings(int pageCount, StudyList studies, string fileName, string protocolNumber)
    {
        var warnings = new List<PdfWarning>();

        if (pageCount > 1)
        {
            warnings.Add(PdfWarning.MultiplePages);
        }

        if (studies.UnrecognizedLineCount > 0)
        {
            warnings.Add(PdfWarning.UnrecognizedLines);
        }

        if (protocolNumber.Length > 0 && FileNameHasAnotherNumber(fileName, protocolNumber))
        {
            warnings.Add(PdfWarning.FileNameNumberMismatch);
        }

        return warnings;
    }

    /// <summary>
    /// Si el nombre del archivo trae números, alguno tiene que ser el del protocolo. Si no trae ninguno, no hay
    /// nada que comparar (doc 05 §4).
    /// </summary>
    private static bool FileNameHasAnotherNumber(string fileName, string protocolNumber)
    {
        MatchCollection numbers = NumberPattern().Matches(Path.GetFileNameWithoutExtension(fileName));
        if (numbers.Count == 0)
        {
            return false;
        }

        foreach (Match number in numbers)
        {
            if (number.Value == protocolNumber)
            {
                return false;
            }
        }

        return true;
    }

    private static ProtocolPdfReadResult Rejected(List<PdfRejectionReason> reasons, List<PdfWarning> warnings, string? errorDetail)
    {
        return new ProtocolPdfReadResult(Order: null, reasons, warnings, errorDetail);
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberPattern();
}
