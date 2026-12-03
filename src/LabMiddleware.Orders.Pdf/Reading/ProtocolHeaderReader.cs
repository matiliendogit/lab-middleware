namespace LabMiddleware.Orders.Pdf.Reading;

/// <summary>Los datos del encabezado del protocolo (doc 05 §2.2).</summary>
public enum HeaderField
{
    ProtocolNumber,
    Age,
    Time,
    Patient,
    Physician,
    HealthInsurance,
    Date,
    NationalId,
    Balance,
}

/// <summary>Lo leído del encabezado: el valor de cada rótulo y el renglón libre. Nunca el DNI ni el saldo.</summary>
public sealed record ProtocolHeader(IReadOnlyDictionary<HeaderField, string> Values, IReadOnlyList<string> FreeTextLines)
{
    /// <summary>El valor del rótulo, o vacío si no estaba.</summary>
    public string Get(HeaderField field)
    {
        return Values.TryGetValue(field, out string? value) ? value : string.Empty;
    }
}

/// <summary>
/// Lee el encabezado por rótulos (doc 05 §4, paso 3): cada rótulo toma las palabras que lo siguen en el mismo
/// renglón hasta el próximo rótulo. Así no importa cuánto se corra la columna derecha (doc 05 §2.2).
/// </summary>
internal static class ProtocolHeaderReader
{
    // Rótulos tal como se imprimen, separados en palabras. "N0" es con cero, no "Nº" (doc 05 §2.2).
    private static readonly (string[] Words, HeaderField Field)[] Labels =
    [
        (["ANALISIS", "N0:"], HeaderField.ProtocolNumber),
        (["EDAD:"], HeaderField.Age),
        (["HORA:"], HeaderField.Time),
        (["PACIENTE:"], HeaderField.Patient),
        (["MEDICO:"], HeaderField.Physician),
        (["OBRA", "SOCIAL:"], HeaderField.HealthInsurance),
        (["FECHA:"], HeaderField.Date),
        (["DNI:"], HeaderField.NationalId),
        (["SALDO", "PESOS:"], HeaderField.Balance),
    ];

    /// <summary>
    /// Lee los renglones del encabezado (los anteriores al primer separador). Los que no tienen ningún rótulo
    /// son el renglón libre (doc 05 §4, paso 4).
    /// </summary>
    public static ProtocolHeader Read(IReadOnlyList<PdfLine> headerLines)
    {
        var values = new Dictionary<HeaderField, string>();
        var freeTextLines = new List<string>();

        foreach (PdfLine line in headerLines)
        {
            bool hasLabel = ReadLabeledValues(line, values);
            if (!hasLabel)
            {
                freeTextLines.Add(line.Text);
            }
        }

        return new ProtocolHeader(values, freeTextLines);
    }

    /// <summary>Agrega a <paramref name="values"/> los rótulos del renglón. Devuelve false si no tenía ninguno.</summary>
    private static bool ReadLabeledValues(PdfLine line, Dictionary<HeaderField, string> values)
    {
        bool hasLabel = false;
        HeaderField? currentField = null;
        var currentValue = new List<string>();
        int index = 0;

        while (index < line.Words.Count)
        {
            (string[] Words, HeaderField Field)? label = FindLabelAt(line, index);
            if (label is null)
            {
                currentValue.Add(line.Words[index].Text);
                index++;
                continue;
            }

            SaveValue(currentField, currentValue, values);
            hasLabel = true;
            currentField = label.Value.Field;
            currentValue = [];
            index += label.Value.Words.Length;
        }

        SaveValue(currentField, currentValue, values);
        return hasLabel;
    }

    private static (string[] Words, HeaderField Field)? FindLabelAt(PdfLine line, int index)
    {
        foreach ((string[] Words, HeaderField Field) label in Labels)
        {
            if (LabelStartsAt(line, index, label.Words))
            {
                return label;
            }
        }

        return null;
    }

    private static bool LabelStartsAt(PdfLine line, int index, string[] labelWords)
    {
        if (index + labelWords.Length > line.Words.Count)
        {
            return false;
        }

        for (int offset = 0; offset < labelWords.Length; offset++)
        {
            if (line.Words[index + offset].Text != labelWords[offset])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Guarda el valor del rótulo. El DNI y el saldo no se guardan nunca (decisión de MATI, 03/12): se leen
    /// solo para saber dónde terminan. Las palabras antes del primer rótulo del renglón no son de nadie.
    /// </summary>
    private static void SaveValue(HeaderField? field, List<string> words, Dictionary<HeaderField, string> values)
    {
        if (field is null || field == HeaderField.NationalId || field == HeaderField.Balance)
        {
            return;
        }

        values[field.Value] = string.Join(" ", words);
    }
}
