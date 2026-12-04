using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace LabMiddleware.Domain.Protocols;

/// <summary>El encabezado de la hoja (Q7, decisión de MATI del 03/12): sin DNI ni saldo, que nunca se guardan.</summary>
public sealed record SheetHeader(
    string Number,
    DateOnly Date,
    string PatientName,
    string AgeText,
    string Physician,
    string HealthInsurance,
    IReadOnlyList<string> FreeTextLines);

/// <summary>Un resultado candidato de una determinación, con el valor ya formateado (D21).</summary>
public sealed record SheetResult(string Value, string Unit, bool HasMark, bool IsDoubtful, bool IsChosen);

/// <summary>Una determinación pedida, en el orden de la hoja (doc 07 §3.3).</summary>
public sealed record SheetDetermination(
    string PracticeCode,
    string PracticeName,
    string? PanelItem,
    DeterminationState State,
    IReadOnlyList<SheetResult> Results);

public enum SheetLineKind
{
    /// <summary>El nombre de un panel (hepatograma); sus ítems van debajo, con sangría.</summary>
    PanelTitle,
    Value,
    Pending,
    OtherDevice,
}

/// <param name="Value">Lo que se imprime en la columna de resultado: "*2,70", "pend.", "otro equipo" o vacío.</param>
public sealed record SheetLine(string Name, bool IsPanelItem, SheetLineKind Kind, string Value, string Unit);

/// <param name="PendingCount">Lo que hace el BS-200E y todavía no está para imprimir (D14).</param>
/// <param name="Fingerprint">Resumen del contenido, para saber si cambió desde la última impresión (doc 07 §3.2).</param>
public sealed record ProtocolSheet(SheetHeader Header, IReadOnlyList<SheetLine> Lines, int PendingCount, string Fingerprint)
{
    public bool IsPartial => PendingCount > 0;
}

/// <summary>
/// Arma la hoja por protocolo (doc 07 §3). Las reglas viven acá y no en el front (regla 13): qué va como
/// pendiente, la marca única y la cuenta del PARCIAL.
/// </summary>
public static class ProtocolSheetBuilder
{
    public const string EditedMark = "*";
    public const string PendingText = "pend.";
    public const string OtherDeviceText = "otro equipo";

    public static ProtocolSheet Build(SheetHeader header, IReadOnlyList<SheetDetermination> determinations)
    {
        var lines = new List<SheetLine>();
        string? currentPanelCode = null;

        foreach (SheetDetermination determination in determinations)
        {
            bool isPanelItem = determination.PanelItem is not null;
            if (isPanelItem && determination.PracticeCode != currentPanelCode)
            {
                lines.Add(new SheetLine(determination.PracticeName, IsPanelItem: false, SheetLineKind.PanelTitle, string.Empty, string.Empty));
            }

            currentPanelCode = isPanelItem ? determination.PracticeCode : null;
            string name = determination.PanelItem ?? determination.PracticeName;
            lines.Add(LineFor(determination, name, isPanelItem));
        }

        int pendingCount = lines.Count(line => line.Kind == SheetLineKind.Pending);
        return new ProtocolSheet(header, lines, pendingCount, FingerprintOf(header, lines));
    }

    private static SheetLine LineFor(SheetDetermination determination, string name, bool isPanelItem)
    {
        if (determination.State == DeterminationState.NotDoneByThisDevice)
        {
            return new SheetLine(name, isPanelItem, SheetLineKind.OtherDevice, OtherDeviceText, string.Empty);
        }

        // D15: pendiente, en revisión o sin código van con la marca mínima. Una calculada en revisión también (06 §6bis).
        SheetResult? result = determination.State == DeterminationState.Received ? ResultToPrint(determination.Results) : null;
        if (result is null)
        {
            return new SheetLine(name, isPanelItem, SheetLineKind.Pending, PendingText, string.Empty);
        }

        // D9: una sola marca para cualquier valor editado o dudoso.
        bool isMarked = result.HasMark || result.IsDoubtful;
        string value = isMarked ? EditedMark + result.Value : result.Value;
        return new SheetLine(name, isPanelItem, SheetLineKind.Value, value, result.Unit);
    }

    /// <summary>El elegido por el operador (R18) o el único. Si hay varios sin elegir, ninguno: nunca se adivina.</summary>
    private static SheetResult? ResultToPrint(IReadOnlyList<SheetResult> results)
    {
        SheetResult? chosen = results.FirstOrDefault(result => result.IsChosen);
        if (chosen is not null)
        {
            return chosen;
        }

        return results.Count == 1 ? results[0] : null;
    }

    private static string FingerprintOf(SheetHeader header, IReadOnlyList<SheetLine> lines)
    {
        var text = new StringBuilder();
        text.AppendLine(string.Join('|', header.Number, header.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), header.PatientName, header.AgeText, header.Physician, header.HealthInsurance));
        text.AppendLine(string.Join('|', header.FreeTextLines));
        foreach (SheetLine line in lines)
        {
            text.AppendLine(string.Join('|', line.Name, line.Kind, line.Value, line.Unit));
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()));
        return Convert.ToHexString(hash);
    }
}
