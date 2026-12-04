using LabMiddleware.Domain.Catalog;

namespace LabMiddleware.Domain.Cross;

/// <summary>
/// Avisos de las determinaciones que calcula el equipo (D23; doc 06 §6bis). El middleware no calcula nada: solo mira
/// si el valor que mandó el equipo vale según el criterio del laboratorio, y si no, lo deja en revisión.
/// Decisión de MATI (03/12): los criterios son constantes del código, acá.
/// </summary>
public static class CalculatedTestRules
{
    /// <summary>[Lab] (doc 06 §6bis, Q18): la LDL calculada vale si TG &lt; 150 y 70 &lt; LDL &lt; 120, sin los límites.</summary>
    public const decimal LdlMaximumTriglycerides = 150m;

    public const decimal LdlMinimum = 70m;

    public const decimal LdlMaximum = 120m;

    /// <summary>[Lab]: el calcio corregido aplica solo con albúmina &lt; 4.</summary>
    public const decimal CorrectedCalciumMaximumAlbumin = 4m;

    private const string LdlPractice = "1040";
    private const string TriglyceridesPractice = "876";
    private const string CorrectedCalciumPractice = "1331";
    private const string AlbuminPractice = "015";

    // P-D4: no se conocen todas las unidades del equipo. Los criterios del laboratorio están en estas unidades;
    // con otra unidad no se evalúan (sería comparar 1,5 g/L contra 150 mg/dL) y queda "no se pudo verificar".
    private const string LipidUnit = "mg/dL";
    private const string AlbuminUnit = "g/dL";

    /// <summary>El caso que corresponde, o null si el valor se puede usar sin aviso.</summary>
    public static DeterminationCase? Check(MappedTest test, ResultToCross result, TestCatalog tests)
    {
        if (test.Kind != TestKind.CalculatedByDevice)
        {
            return null;
        }

        switch (test.Determination.PracticeCode)
        {
            case LdlPractice:
                return CheckCalculatedLdl(result, tests);
            case CorrectedCalciumPractice:
                return CheckCorrectedCalcium(result, tests);
            default:
                return null;
        }
    }

    private static DeterminationCase? CheckCalculatedLdl(ResultToCross result, TestCatalog tests)
    {
        decimal? ldl = ValueInUnit(result.ValueDecimal, result.Unit, LipidUnit);
        decimal? triglycerides = FindSampleValue(result, tests, TriglyceridesPractice, LipidUnit);
        if (ldl is null || triglycerides is null)
        {
            return Unverifiable("No se pudo verificar el criterio de la LDL calculada: falta la TG de la muestra o viene en otra unidad.");
        }

        bool triglyceridesOk = triglycerides.Value < LdlMaximumTriglycerides;
        bool ldlOk = ldl.Value > LdlMinimum && ldl.Value < LdlMaximum;
        if (triglyceridesOk && ldlOk)
        {
            return null;
        }

        string reason = triglyceridesOk
            ? "Criterio no cumplido (LDL fuera de 70 a 120): medir LDL directa."
            : "Criterio no cumplido (TG 150 o más): medir LDL directa.";
        return new DeterminationCase(ReviewCaseType.LdlCriteriaNotMet, reason, CaseProposal.None);
    }

    private static DeterminationCase? CheckCorrectedCalcium(ResultToCross result, TestCatalog tests)
    {
        decimal? albumin = FindSampleValue(result, tests, AlbuminPractice, AlbuminUnit);
        if (albumin is null)
        {
            return Unverifiable("No se pudo verificar el calcio corregido: falta la albúmina de la muestra o viene en otra unidad.");
        }

        if (albumin.Value < CorrectedCalciumMaximumAlbumin)
        {
            return null;
        }

        return new DeterminationCase(ReviewCaseType.CorrectedCalciumNotApplicable, "No aplica: albúmina 4 o más.", CaseProposal.None);
    }

    /// <summary>El valor de otra prueba de la misma muestra que va a esa práctica (cualquier variante), en la unidad pedida.</summary>
    private static decimal? FindSampleValue(ResultToCross result, TestCatalog tests, string practiceCode, string unit)
    {
        foreach (SampleValue value in result.SampleValues)
        {
            MappedTest? test = tests.Resolve(value.TestCode).Test;
            if (test is not null && test.Determination.PracticeCode == practiceCode)
            {
                return ValueInUnit(value.Value, value.Unit, unit);
            }
        }

        return null;
    }

    private static decimal? ValueInUnit(decimal? value, string unit, string expectedUnit)
    {
        bool sameUnit = string.Equals(unit, expectedUnit, StringComparison.OrdinalIgnoreCase);
        return sameUnit ? value : null;
    }

    private static DeterminationCase Unverifiable(string reason)
    {
        return new DeterminationCase(ReviewCaseType.CalculatedCriteriaUnverifiable, reason, CaseProposal.None);
    }
}
