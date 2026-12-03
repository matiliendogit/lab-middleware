namespace LabMiddleware.Orders.Pdf.Tests.TestData;

/// <summary>
/// Los dos protocolos de ejemplo del laboratorio (doc 05; datos ficticios), copiados campo por campo de
/// <c>datos-locales/pdf/P 167541 LEZANO.pdf</c> y <c>P 167662 GIMENEZ.pdf</c>. El DNI y el saldo son inventados:
/// los reales no se leyeron ni se copian.
/// </summary>
internal static class ExampleProtocols
{
    public const string FakeNationalId = "12345678";
    public const string FakeBalance = "987.65";

    /// <summary>"Hoy" para las pruebas: los dos ejemplos son de antes (26/11 y 30/11).</summary>
    public static readonly DateOnly Today = new(2026, 12, 3);

    public static MockProtocol Lezano167541 { get; } = new(
        Number: "167541",
        Age: "75",
        Time: "7:23AM",
        Patient: "LEZANO ARTURO OSCAR",
        Physician: "GARCIA BEATRIZ",
        HealthInsurance: "I.N.S.S.J.P.(AMBULAT",
        Date: "26/11/2026",
        NationalId: FakeNationalId,
        Balance: FakeBalance,
        FreeTextLines: ["MARTES/ TOMA SERVAL, COLESTEROL Y PROSTATA"],
        Studies:
        [
            new MockStudy("475", "HEMOGRAMA"),
            new MockStudy("412", "GLUCOSA"),
            new MockStudy("902", "UREA"),
            new MockStudy("192", "CREATININA"),
            new MockStudy(
                "481",
                "HEPATOGRAMA",
                new MockItemLine("GOT:", "BIL T:"),
                new MockItemLine("GPT:", "BIL D:"),
                new MockItemLine("FAL:", "BIL I:")),
            new MockStudy("174", "COLESTEROL"),
            new MockStudy("876", "TRIGLICERIDOS"),
            new MockStudy("420", "GGT"),
            new MockStudy("1070", "HEMOGLOBINA GLICADA (HbA1c)"),
            new MockStudy("711", "ORINA COMPLETA"),
            new MockStudy("001", "ACTO BIOQUIMICO"),
        ]);

    public static MockProtocol Gimenez167662 { get; } = new(
        Number: "167662",
        Age: "63",
        Time: "7:53AM",
        Patient: "GIMENEZ NORA DELIA",
        Physician: "LAROSE JOHNSON",
        HealthInsurance: "SEMPRE",
        Date: "30/11/2026",
        NationalId: FakeNationalId,
        Balance: FakeBalance,
        FreeTextLines: ["UTI C5"],
        Studies:
        [
            new MockStudy("475", "HEMOGRAMA"),
            new MockStudy("412", "GLUCOSA"),
            new MockStudy("902", "UREA"),
            new MockStudy("192", "CREATININA"),
            new MockStudy("546", "IONOGRAMA", new MockItemLine("Na:"), new MockItemLine("K:")),
            new MockStudy("05", "ACIDO BASE NORMOGRAMA"),
            new MockStudy("1001", "ACTO BIOQUIMICO INTERNADO"),
            new MockStudy("592", "LACTATO"),
            new MockStudy("168", "CLORO PLASMATICO"),
        ]);
}
