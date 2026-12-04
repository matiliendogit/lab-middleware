using System.Globalization;
using System.Text;

namespace LabMiddleware.Domain.Cross;

/// <summary>
/// Compara el texto extra del PID-5 (lo que se tipeó después del protocolo) con el paciente del PDF (doc 06 §2.5).
/// Decisión de MATI (03/12): cada palabra de 3 letras o más tiene que estar en el nombre del paciente. No importan
/// mayúsculas ni tildes. Se saltean DIL, los factores y lo que tiene números (habitaciones como H12). Las iniciales
/// de 2 letras no se comparan.
/// </summary>
public static class PatientNameMatcher
{
    private const int MinimumComparableLength = 3;
    private const string DilutionWord = "DIL";

    // El nombre del PDF puede traer "APELLIDO, NOMBRE": la coma no es parte de la palabra.
    private static readonly char[] WordSeparators = [' ', ',', '.'];

    /// <summary>Si alguna palabra comparable del texto extra no está en el nombre del paciente.</summary>
    public static bool Contradicts(string extraText, string patientName)
    {
        HashSet<string> nameWords = NormalizedWords(patientName);
        foreach (string word in ComparableWords(extraText))
        {
            if (!nameWords.Contains(word))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Si hay al menos una palabra comparable y todas están en el nombre: el apellido confirma el protocolo.</summary>
    public static bool Confirms(string extraText, string patientName)
    {
        List<string> words = ComparableWords(extraText);
        return words.Count > 0 && !Contradicts(extraText, patientName);
    }

    private static List<string> ComparableWords(string extraText)
    {
        var comparable = new List<string>();
        foreach (string word in NormalizedWords(extraText))
        {
            bool isLongEnough = word.Length >= MinimumComparableLength;
            bool hasDigits = word.Any(char.IsDigit);
            bool isDilution = word == DilutionWord;
            if (isLongEnough && !hasDigits && !isDilution)
            {
                comparable.Add(word);
            }
        }

        return comparable;
    }

    /// <summary>Las palabras en mayúsculas y sin tildes: GÓMEZ y Gomez son la misma.</summary>
    private static HashSet<string> NormalizedWords(string text)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        foreach (string word in text.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            words.Add(RemoveAccents(word).ToUpperInvariant());
        }

        return words;
    }

    private static string RemoveAccents(string word)
    {
        string decomposed = word.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (char character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
