using System.Text.RegularExpressions;
using LabMiddleware.Application.Orders;

namespace LabMiddleware.Orders.Pdf.Reading;

/// <summary>Lo leído de la lista de estudios.</summary>
/// <param name="UnrecognizedLineCount">Renglones que no son estudio, ni subítem, ni separador. Van como aviso.</param>
public sealed record StudyList(IReadOnlyList<OrderedPractice> Practices, int UnrecognizedLineCount);

/// <summary>
/// Lee la lista de estudios (doc 05 §2.3 y §4, paso 5): cada renglón <c>CÓDIGO- NOMBRE</c> es un estudio, y los
/// renglones sin código hasta el próximo separador son subítems impresos del estudio anterior.
/// </summary>
internal static partial class StudyListReader
{
    // Los separadores tienen 49 guiones en los ejemplos; se acepta cualquier renglón de 10 guiones o más.
    private const int MinimumSeparatorLength = 10;

    // Un subítem termina en dos puntos: "GOT:", "BIL T:" (doc 05 §2.3).
    private const char ItemEnd = ':';

    public static bool IsSeparator(PdfLine line)
    {
        string text = line.Text;
        return text.Length >= MinimumSeparatorLength && text.All(character => character == '-');
    }

    /// <summary>Lee los renglones que siguen al primer separador.</summary>
    public static StudyList Read(IReadOnlyList<PdfLine> lines)
    {
        var practices = new List<OrderedPractice>();
        List<string>? currentItems = null;
        int unrecognizedLineCount = 0;

        foreach (PdfLine line in lines)
        {
            if (IsSeparator(line))
            {
                continue;
            }

            Match study = StudyLinePattern().Match(line.Text);
            if (study.Success)
            {
                // La lista de subítems se sigue llenando con los renglones que vienen después, hasta el próximo estudio.
                currentItems = [];
                string code = study.Groups["code"].Value;
                string name = study.Groups["name"].Value.Trim();
                practices.Add(new OrderedPractice(code, name, currentItems));
                continue;
            }

            if (currentItems is null)
            {
                unrecognizedLineCount++;
                continue;
            }

            currentItems.AddRange(SplitItems(line));
        }

        return new StudyList(practices, unrecognizedLineCount);
    }

    /// <summary>
    /// Separa los subítems de un renglón, que pueden venir en dos columnas ("GOT:" y "BIL T:"). Se guardan sin los
    /// dos puntos. Si al final quedan palabras sin dos puntos, se guardan igual como un subítem: no se descarta nada.
    /// </summary>
    private static List<string> SplitItems(PdfLine line)
    {
        var items = new List<string>();
        var currentWords = new List<string>();

        foreach (PdfWord word in line.Words)
        {
            if (word.Text.EndsWith(ItemEnd))
            {
                currentWords.Add(word.Text.TrimEnd(ItemEnd));
                items.Add(string.Join(" ", currentWords));
                currentWords = [];
            }
            else
            {
                currentWords.Add(word.Text);
            }
        }

        if (currentWords.Count > 0)
        {
            items.Add(string.Join(" ", currentWords));
        }

        return items;
    }

    // Código: dígitos pegados a un guion ("475-", "05-", "1070-"). El nombre es el resto del renglón.
    [GeneratedRegex(@"^(?<code>\d+)-(?<name>.*)$")]
    private static partial Regex StudyLinePattern();
}
