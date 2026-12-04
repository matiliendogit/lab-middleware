using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace LabMiddleware.Orders.Pdf.Reading;

/// <summary>Una palabra del PDF y dónde empieza, en puntos desde el borde izquierdo.</summary>
public sealed record PdfWord(string Text, double Left);

/// <summary>Un renglón del PDF: sus palabras, de izquierda a derecha.</summary>
public sealed record PdfLine(int PageNumber, IReadOnlyList<PdfWord> Words)
{
    public string Text => string.Join(" ", Words.Select(word => word.Text));
}

/// <summary>
/// Arma los renglones de un PDF a partir de las palabras con su posición (doc 05 §4, pasos 1 y 2).
/// Las coordenadas solo se usan para esto: los datos se leen por rótulos, no por posición.
/// </summary>
internal static class PdfLineReader
{
    // Palabras con la misma línea base, con esta tolerancia, son del mismo renglón. En los ejemplos coinciden exacto.
    private const double SameLineTolerance = 2.0;

    /// <summary>Los renglones de todas las páginas, en orden: página por página y de arriba hacia abajo.</summary>
    public static List<PdfLine> ReadLines(PdfDocument document)
    {
        var lines = new List<PdfLine>();

        foreach (Page page in document.GetPages())
        {
            lines.AddRange(ReadPageLines(page));
        }

        return lines;
    }

    private static List<PdfLine> ReadPageLines(Page page)
    {
        List<PositionedWord> words = ReadWordsTopToBottom(page);

        var lines = new List<PdfLine>();
        var currentWords = new List<PdfWord>();
        double currentBaseline = double.NaN;

        foreach (PositionedWord positioned in words)
        {
            bool startsNewLine = currentWords.Count > 0 && Math.Abs(positioned.Baseline - currentBaseline) > SameLineTolerance;
            if (startsNewLine)
            {
                lines.Add(NewLine(page.Number, currentWords));
                currentWords = [];
            }

            if (currentWords.Count == 0)
            {
                currentBaseline = positioned.Baseline;
            }

            currentWords.Add(positioned.Word);
        }

        if (currentWords.Count > 0)
        {
            lines.Add(NewLine(page.Number, currentWords));
        }

        return lines;
    }

    /// <summary>
    /// Las palabras ordenadas por su línea base, de arriba hacia abajo. En un PDF la coordenada vertical
    /// crece hacia arriba, así que el primer renglón es el de la Y más alta.
    /// </summary>
    private static List<PositionedWord> ReadWordsTopToBottom(Page page)
    {
        var words = new List<PositionedWord>();
        foreach (Word word in page.GetWords())
        {
            double baseline = word.Letters[0].StartBaseLine.Y;
            words.Add(new PositionedWord(baseline, new PdfWord(word.Text, word.BoundingBox.Left)));
        }

        words.Sort((first, second) => second.Baseline.CompareTo(first.Baseline));
        return words;
    }

    private static PdfLine NewLine(int pageNumber, List<PdfWord> words)
    {
        List<PdfWord> leftToRight = words.OrderBy(word => word.Left).ToList();
        return new PdfLine(pageNumber, leftToRight);
    }

    private sealed record PositionedWord(double Baseline, PdfWord Word);
}
