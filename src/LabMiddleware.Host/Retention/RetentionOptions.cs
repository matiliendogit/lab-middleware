using System.Globalization;

namespace LabMiddleware.Host.Retention;

/// <summary>La retención por jornada (D20, doc 03 §6). La hora de inicio depende del laboratorio: va en appsettings (D29).</summary>
public sealed class RetentionOptions
{
    public const string SectionName = "Retention";

    /// <summary>Hora de inicio de la jornada, "HH:mm". El laboratorio usa 7:00.</summary>
    public string WorkdayStart { get; set; } = "07:00";

    public TimeOnly ParseWorkdayStart()
    {
        return TimeOnly.ParseExact(WorkdayStart, "HH:mm", CultureInfo.InvariantCulture);
    }
}

/// <summary>Lo que dejó la última purga, para la barra de estado (doc 03 §6: se avisa lo que superó la retención).</summary>
public sealed class RetentionStatus
{
    /// <summary>Resultados que superaron la retención y no se borraron porque están sin resolver.</summary>
    public int OverdueCount { get; set; }
}
