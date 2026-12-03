namespace LabMiddleware.Domain.Cross;

/// <summary>
/// Números de protocolo que pueden ser un error de tipeo del otro (doc 06 §4): un dígito distinto, dos dígitos vecinos
/// invertidos, o un dígito de más o de menos. Solo sirve para sugerir: nunca se asigna por esto.
/// </summary>
public static class ProtocolNumberSimilarity
{
    public static bool AreSimilar(string typed, string existing)
    {
        if (typed == existing)
        {
            return false;
        }

        if (typed.Length == existing.Length)
        {
            return DifferInOneDigit(typed, existing) || DifferBySwappingNeighbours(typed, existing);
        }

        return Math.Abs(typed.Length - existing.Length) == 1 && DifferByOneExtraDigit(typed, existing);
    }

    /// <summary>167542 contra 167541.</summary>
    private static bool DifferInOneDigit(string first, string second)
    {
        int differences = 0;
        for (int index = 0; index < first.Length; index++)
        {
            if (first[index] != second[index])
            {
                differences++;
            }
        }

        return differences == 1;
    }

    /// <summary>167514 contra 167541: los dos últimos dígitos invertidos.</summary>
    private static bool DifferBySwappingNeighbours(string first, string second)
    {
        for (int index = 0; index < first.Length - 1; index++)
        {
            bool swapped = first[index] == second[index + 1] && first[index + 1] == second[index];
            bool restEqual = first[..index] == second[..index] && first[(index + 2)..] == second[(index + 2)..];
            if (first[index] != second[index] && swapped && restEqual)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>1675411 contra 167541: sacando un dígito del más largo quedan iguales.</summary>
    private static bool DifferByOneExtraDigit(string first, string second)
    {
        string longer = first.Length > second.Length ? first : second;
        string shorter = first.Length > second.Length ? second : first;

        for (int index = 0; index < longer.Length; index++)
        {
            string withoutOne = longer.Remove(index, 1);
            if (withoutOne == shorter)
            {
                return true;
            }
        }

        return false;
    }
}
