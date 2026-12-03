using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Domain.Editing;

/// <summary>
/// El estado de una determinación que hace este equipo, a partir de sus datos (doc 06 §8). Es la única regla: la
/// usan todas las acciones del operador después de cambiar algo.
/// </summary>
public static class DeterminationStatus
{
    /// <param name="currentResultCount">Cuántos resultados tiene asignados (vigentes).</param>
    /// <param name="hasChosenResult">Si el operador eligió uno, cuando hay varios (R18).</param>
    /// <param name="hasOpenCase">Si tiene un caso abierto: duplicado, dilución a confirmar, criterio, operando.</param>
    public static DeterminationState Decide(int currentResultCount, bool hasChosenResult, bool hasOpenCase)
    {
        if (currentResultCount == 0)
        {
            return DeterminationState.Pending;
        }

        if (hasOpenCase)
        {
            return DeterminationState.InReview;
        }

        // R18: con varios resultados, hasta que el operador elija, la hoja la muestra en revisión.
        bool severalWithoutChoice = currentResultCount > 1 && !hasChosenResult;
        if (severalWithoutChoice)
        {
            return DeterminationState.InReview;
        }

        return DeterminationState.Received;
    }
}
