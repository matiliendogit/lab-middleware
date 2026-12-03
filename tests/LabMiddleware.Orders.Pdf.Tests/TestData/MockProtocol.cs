using LabMiddleware.Application.Orders;

namespace LabMiddleware.Orders.Pdf.Tests.TestData;

/// <summary>Un renglón de subítems de un panel, en una o dos columnas ("GOT:" y "BIL T:").</summary>
public sealed record MockItemLine(string Left, string? Right = null);

/// <summary>Un estudio de la lista: código, nombre y los renglones de subítems que lleva debajo.</summary>
public sealed record MockStudy(string Code, string Name, params MockItemLine[] ItemLines)
{
    /// <summary>Los subítems en orden de lectura, sin los dos puntos, como los devuelve el lector.</summary>
    public List<string> ExpectedItems()
    {
        var items = new List<string>();
        foreach (MockItemLine line in ItemLines)
        {
            items.Add(line.Left.TrimEnd(':'));
            if (line.Right is not null)
            {
                items.Add(line.Right.TrimEnd(':'));
            }
        }

        return items;
    }
}

/// <summary>
/// Un protocolo sintético con la forma de los del LIS (doc 05 §2). Con <see cref="MockProtocolPdf"/> se convierte
/// en PDF, y con <see cref="ExpectedOrder"/> da el pedido que el lector tiene que devolver.
/// </summary>
public sealed record MockProtocol(
    string Number,
    string Age,
    string Time,
    string Patient,
    string Physician,
    string HealthInsurance,
    string Date,
    string NationalId,
    string Balance,
    IReadOnlyList<string> FreeTextLines,
    IReadOnlyList<MockStudy> Studies)
{
    /// <summary>Desde qué estudio pasa a la página 2. Null: todo en una página, como en los ejemplos.</summary>
    public int? SecondPageFromStudy { get; init; }

    public ProtocolOrder ExpectedOrder()
    {
        var practices = new List<OrderedPractice>();
        foreach (MockStudy study in Studies)
        {
            practices.Add(new OrderedPractice(study.Code, study.Name, study.ExpectedItems()));
        }

        DateOnly date = DateOnly.ParseExact(Date, "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var patient = new OrderPatient(Patient, Age, Physician, HealthInsurance);
        return new ProtocolOrder(Number, date, Time, patient, FreeTextLines, practices);
    }
}
