using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace LabMiddleware.Orders.Pdf.Tests.TestData;

/// <summary>
/// Genera el PDF de un <see cref="MockProtocol"/> imitando los ejemplos del LIS (doc 05 §2): A4, letra de 8 puntos,
/// margen izquierdo de unos 35 pt, encabezado de cuatro renglones y la lista entre separadores de 49 guiones.
/// La columna derecha se corre según el largo del texto de la izquierda, como hace el LIS (doc 05 §2.2).
/// </summary>
internal static class MockProtocolPdf
{
    private const double FontSize = 8;
    private const double LabelLeft = 35.8;
    private const double CodeLeft = 33.6;
    private const double TopBaseline = 819.6;
    private const double HeaderStep = 25.4;
    private const double LineStep = 13.4;

    // El LIS arma cada renglón con espacios: la columna siguiente empieza unos caracteres después del texto anterior.
    private const double CharacterWidth = 4.4;
    private const int CharactersBetweenColumns = 6;

    // Columna de la derecha en los renglones de subítems ("BIL T:" en el ejemplo 167541).
    private const double SecondItemColumnLeft = 90.0;

    public const string Separator = "-------------------------------------------------";

    public static byte[] Render(MockProtocol protocol)
    {
        var document = new PdfDocumentBuilder();
        PdfDocumentBuilder.AddedFont font = document.AddStandard14Font(Standard14Font.Helvetica);
        var writer = new PageWriter(document, font);

        writer.HeaderRow($"ANALISIS N0: {protocol.Number}", $"EDAD: {protocol.Age}", $"HORA: {protocol.Time}");
        writer.HeaderRow($"PACIENTE: {protocol.Patient}", $"MEDICO: {protocol.Physician}");
        writer.HeaderRow($"OBRA SOCIAL: {protocol.HealthInsurance}", $"FECHA: {protocol.Date}");
        writer.HeaderRow($"DNI: {protocol.NationalId}", $"SALDO PESOS: {protocol.Balance}");

        foreach (string freeText in protocol.FreeTextLines)
        {
            writer.Line(freeText, CodeLeft);
        }

        WriteStudies(protocol, writer);
        return document.Build();
    }

    private static void WriteStudies(MockProtocol protocol, PageWriter writer)
    {
        for (int index = 0; index < protocol.Studies.Count; index++)
        {
            if (index == protocol.SecondPageFromStudy)
            {
                writer.NewPage();
            }

            // Como en los ejemplos: un separador antes de cada estudio y ninguno después del último.
            writer.Line(Separator, LabelLeft);

            MockStudy study = protocol.Studies[index];
            writer.Line($"{study.Code}- {study.Name}", CodeLeft);
            foreach (MockItemLine itemLine in study.ItemLines)
            {
                writer.ItemLine(itemLine);
            }
        }
    }

    /// <summary>Escribe renglón por renglón, de arriba hacia abajo, y cambia de página cuando se le pide.</summary>
    private sealed class PageWriter(PdfDocumentBuilder document, PdfDocumentBuilder.AddedFont font)
    {
        private PdfPageBuilder _page = document.AddPage(PageSize.A4);
        private double _baseline = TopBaseline;

        public void HeaderRow(params string[] columns)
        {
            double left = LabelLeft;
            foreach (string column in columns)
            {
                Write(column, left);
                left += (column.Length + CharactersBetweenColumns) * CharacterWidth;
            }

            _baseline -= HeaderStep;
        }

        public void Line(string text, double left)
        {
            Write(text, left);
            _baseline -= LineStep;
        }

        public void ItemLine(MockItemLine itemLine)
        {
            Write(itemLine.Left, LabelLeft);
            if (itemLine.Right is not null)
            {
                Write(itemLine.Right, SecondItemColumnLeft);
            }

            _baseline -= LineStep;
        }

        public void NewPage()
        {
            _page = document.AddPage(PageSize.A4);
            _baseline = TopBaseline;
        }

        private void Write(string text, double left)
        {
            _page.AddText(text, FontSize, new PdfPoint(left, _baseline), font);
        }
    }
}
