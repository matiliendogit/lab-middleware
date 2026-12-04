namespace LabMiddleware.Domain.Retention;

/// <summary>
/// La jornada del laboratorio (doc 03 §6, D20): va de la hora de inicio (7:00) de un día a la misma hora del día
/// siguiente, en hora local de la PC host. La hora de inicio es configuración (D29).
/// </summary>
public static class Workday
{
    /// <summary>La jornada de un instante: lo que llega el 1/12 a las 6:50 es de la jornada del 30/11.</summary>
    public static DateOnly Of(DateTime localTime, TimeOnly start)
    {
        DateOnly day = DateOnly.FromDateTime(localTime);
        bool isBeforeStart = TimeOnly.FromDateTime(localTime) < start;
        return isBeforeStart ? day.AddDays(-1) : day;
    }

    public static DateTime StartOf(DateOnly workday, TimeOnly start)
    {
        return workday.ToDateTime(start);
    }

    /// <summary>
    /// Regla de purga: en la jornada D se borra lo de la jornada D-2 o anterior, o sea, todo lo cuya última
    /// actividad sea anterior al inicio de la jornada D-1. Así nada se pierde antes de 24 h de cerrada su jornada.
    /// </summary>
    public static DateTime PurgeCutoff(DateTime localNow, TimeOnly start)
    {
        DateOnly previousWorkday = Of(localNow, start).AddDays(-1);
        return StartOf(previousWorkday, start);
    }

    /// <summary>El próximo inicio de jornada: cuándo corre la próxima purga.</summary>
    public static DateTime NextStart(DateTime localNow, TimeOnly start)
    {
        DateOnly nextWorkday = Of(localNow, start).AddDays(1);
        return StartOf(nextWorkday, start);
    }
}
