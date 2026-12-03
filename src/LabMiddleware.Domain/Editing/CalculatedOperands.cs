namespace LabMiddleware.Domain.Editing;

/// <summary>Una determinación del LIS por código: la práctica y, si es un panel, el ítem (GOT del 481).</summary>
public sealed record DeterminationKey(string PracticeCode, string? PanelItem);

/// <summary>
/// De qué determinaciones depende cada prueba que calcula el equipo (D23; doc 06 §6bis). Sirve para avisar: si se
/// edita un operando después de que el equipo calculó, la calculada va a revisión. El middleware no recalcula nada.
/// Decisión de MATI (03/12): son constantes del código, como los criterios de <c>CalculatedTestRules</c>.
/// </summary>
public static class CalculatedOperands
{
    private const string Hepatogram = "481";
    private const string Cholesterol = "174";
    private const string Triglycerides = "876";
    private const string Hdl = "1035";
    private const string Calcium = "133";
    private const string Albumin = "015";
    private const string Creatinine24Hours = "1923";
    private const string SerumCreatinineTyped = "1921";
    private const string DiuresisTyped = "1931";

    // Por código de la prueba calculada en el equipo (doc 09), texto exacto.
    private static readonly Dictionary<string, DeterminationKey[]> OperandsByCalculatedTest = new(StringComparer.Ordinal)
    {
        // BI y BI Wiener: BT y BD del hepatograma.
        ["1103"] = [new(Hepatogram, "BT"), new(Hepatogram, "BD")],
        ["1104"] = [new(Hepatogram, "BT"), new(Hepatogram, "BD")],

        // LDL calculada [Lab]: COL, TG y HDL.
        ["10402"] = [new(Cholesterol, null), new(Triglycerides, null), new(Hdl, null)],

        // Colesterol no HDL: COL y HDL.
        ["3910"] = [new(Cholesterol, null), new(Hdl, null)],

        // Calcio corregido: CA y albúmina.
        ["1331"] = [new(Calcium, null), new(Albumin, null)],

        // Clearance [Lab]: creatinina de 24 h, y la creatinina en suero y la diuresis que se tipean en el equipo.
        ["193"] = [new(Creatinine24Hours, null), new(SerumCreatinineTyped, null), new(DiuresisTyped, null)],

        // Calcio iónico [Lab]: CA y proteínas totales. Las proteínas totales no tienen código en el mapeo todavía.
        ["134"] = [new(Calcium, null)],
    };

    /// <summary>Si la prueba calculada <paramref name="calculatedTestCode"/> usa la determinación editada.</summary>
    public static bool DependsOn(string calculatedTestCode, DeterminationKey editedDetermination)
    {
        if (!OperandsByCalculatedTest.TryGetValue(calculatedTestCode, out DeterminationKey[]? operands))
        {
            return false;
        }

        return operands.Contains(editedDetermination);
    }
}
