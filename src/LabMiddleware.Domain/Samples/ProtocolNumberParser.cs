using System.Globalization;
using System.Text.RegularExpressions;

namespace LabMiddleware.Domain.Samples;

/// <summary>
/// Descompone el texto que el personal tipea para identificar una muestra: protocolo, varios protocolos,
/// dilución y texto extra (doc 04 §4.1). Es una convención del laboratorio, no de un equipo en particular.
/// <example>
/// "167604/5 PEREZ H12" → protocolos 167604 y 167605, texto extra "PEREZ H12".
/// "167541 DIL 1/5" → protocolo 167541, factor 5 propuesto.
/// </example>
/// </summary>
public static class ProtocolNumberParser
{
    private const char ProtocolSeparator = '/';

    // Q22: hasta 3 protocolos es lo habitual; 4 nunca pasó.
    private const int UsualMaximumOfProtocols = 3;

    // Un factor de 1 no diluye: desde 2 en adelante.
    private const int MinimumDilutionFactor = 2;

    // Q21: la dilución es siempre "DIL 1/N". Por decisión de MATI (02/12) los espacios son opcionales
    // y no importan las mayúsculas: "DIL1/5", "dil 1 / 5". El grupo "factor" es la N.
    private static readonly Regex DilutionPattern = new(
        @"DIL\s*1\s*/\s*(?<factor>\d+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // "DIL" que no sigue con una letra: detecta una dilución mal escrita ("DIL", "dil 1:5"),
    // pero no un apellido como "DILLON".
    private static readonly Regex DilutionWordPattern = new(
        @"DIL(?![A-Z])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static SampleIdentification Parse(string text)
    {
        var issues = new List<SampleIdentificationIssue>();

        // Paso 1 (R19, R20): sin espacios a la izquierda, tiene que empezar con un número.
        string trimmedText = text.TrimStart();
        string baseNumber = ReadLeadingDigits(trimmedText, 0);
        if (baseNumber.Length == 0)
        {
            issues.Add(SampleIdentificationIssue.NoProtocol);
            return new SampleIdentification(text, [], null, null, trimmedText.Trim(), issues);
        }

        // Pasos 2 y 3 (D26): número base y sufijos pegados con barra, como en 167604/5.
        List<string> suffixes = ReadProtocolSuffixes(trimmedText, baseNumber.Length);
        List<string> protocols = ExpandProtocols(baseNumber, suffixes, issues);

        int lengthOfProtocolPart = baseNumber.Length + CountCharactersOfSuffixes(suffixes);
        string rest = trimmedText.Substring(lengthOfProtocolPart);

        // Paso 4 (D25): dilución "DIL 1/N".
        DilutionReading dilution = ReadDilution(rest, issues);

        // Una barra que sobra no es de varios protocolos ni de dilución: no se adivina.
        if (dilution.RestWithoutDilution.Contains(ProtocolSeparator))
        {
            issues.Add(SampleIdentificationIssue.UnrecognizedSlash);
        }

        // Paso 5: lo que queda es texto extra.
        string extraText = dilution.RestWithoutDilution.Trim();

        return new SampleIdentification(text, protocols, dilution.Text, dilution.Factor, extraText, issues);
    }

    /// <summary>Devuelve los dígitos (0 a 9) que hay desde <paramref name="start"/>; vacío si no hay ninguno.</summary>
    private static string ReadLeadingDigits(string text, int start)
    {
        int end = start;
        while (end < text.Length && char.IsAsciiDigit(text[end]))
        {
            end++;
        }

        return text.Substring(start, end - start);
    }

    /// <summary>
    /// Lee los sufijos de varios protocolos: cada barra pegada seguida de dígitos ("/5", "/600").
    /// Devuelve solo los dígitos de cada sufijo, en orden.
    /// </summary>
    private static List<string> ReadProtocolSuffixes(string text, int start)
    {
        var suffixes = new List<string>();
        int position = start;

        while (position < text.Length && text[position] == ProtocolSeparator)
        {
            string suffix = ReadLeadingDigits(text, position + 1);
            if (suffix.Length == 0)
            {
                break;
            }

            suffixes.Add(suffix);
            position += 1 + suffix.Length;
        }

        return suffixes;
    }

    /// <summary>Cada sufijo ocupa su barra más sus dígitos.</summary>
    private static int CountCharactersOfSuffixes(List<string> suffixes)
    {
        int count = 0;
        foreach (string suffix in suffixes)
        {
            count += 1 + suffix.Length;
        }

        return count;
    }

    /// <summary>
    /// D26 y Q22: cada sufijo reemplaza tantos dígitos finales del número base como dígitos tenga
    /// (167604/5 → 167605; 167599/600 → 167600). Si el resultado no es mayor que el anterior, o el sufijo
    /// es más largo que el número base, es ambiguo: no se expande y queda solo el número base.
    /// </summary>
    private static List<string> ExpandProtocols(string baseNumber, List<string> suffixes, List<SampleIdentificationIssue> issues)
    {
        var protocols = new List<string> { baseNumber };

        foreach (string suffix in suffixes)
        {
            if (suffix.Length > baseNumber.Length)
            {
                issues.Add(SampleIdentificationIssue.AmbiguousMultipleProtocols);
                return [baseNumber];
            }

            string keptDigits = baseNumber.Substring(0, baseNumber.Length - suffix.Length);
            string nextProtocol = keptDigits + suffix;
            string previousProtocol = protocols[protocols.Count - 1];

            // Los dos tienen el mismo largo y solo dígitos: comparar el texto es comparar el número.
            bool isGreater = string.CompareOrdinal(nextProtocol, previousProtocol) > 0;
            if (!isGreater)
            {
                issues.Add(SampleIdentificationIssue.AmbiguousMultipleProtocols);
                return [baseNumber];
            }

            protocols.Add(nextProtocol);
        }

        if (protocols.Count > UsualMaximumOfProtocols)
        {
            issues.Add(SampleIdentificationIssue.MoreThanThreeProtocols);
        }

        return protocols;
    }

    private sealed record DilutionReading(string? Text, int? Factor, string RestWithoutDilution);

    /// <summary>
    /// Busca "DIL 1/N" en el resto del texto. Si está bien escrito y N es 2 o más, propone el factor.
    /// Si aparece "DIL" de otra forma, no hay factor y va a revisión (Q21).
    /// </summary>
    private static DilutionReading ReadDilution(string rest, List<SampleIdentificationIssue> issues)
    {
        Match match = DilutionPattern.Match(rest);
        if (!match.Success)
        {
            if (DilutionWordPattern.IsMatch(rest))
            {
                issues.Add(SampleIdentificationIssue.DilutionWithoutFactor);
            }

            return new DilutionReading(null, null, rest);
        }

        string restWithoutDilution = rest.Remove(match.Index, match.Length);
        int? factor = ReadDilutionFactor(match.Groups["factor"].Value);
        if (factor is null)
        {
            issues.Add(SampleIdentificationIssue.DilutionWithoutFactor);
        }

        return new DilutionReading(match.Value, factor, restWithoutDilution);
    }

    /// <summary>Devuelve N si es un número de 2 en adelante; si no (0, 1 o demasiado grande), null.</summary>
    private static int? ReadDilutionFactor(string digits)
    {
        bool isNumber = int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int factor);
        if (!isNumber || factor < MinimumDilutionFactor)
        {
            return null;
        }

        return factor;
    }
}
