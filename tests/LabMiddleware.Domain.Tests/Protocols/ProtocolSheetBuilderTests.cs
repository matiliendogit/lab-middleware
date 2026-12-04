using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Domain.Tests.Protocols;

/// <summary>La hoja por protocolo (doc 07 §3). La referencia es el ejemplo del 167541 ficticio de 07 §3.1.</summary>
[TestFixture]
public class ProtocolSheetBuilderTests
{
    private static readonly SheetHeader Header = new(
        "167541", new DateOnly(2026, 11, 26), "LEZANO ARTURO OSCAR", "75", "DR. PEREZ", "PAMI", ["MARTES/ TOMA SERVAL"]);

    // La hoja de referencia: cada renglón como "nombre | resultado | unidad", con dos espacios de sangría en un panel.
    private const string ReferenceSheet = """
        Hemograma | otro equipo |
        Glucosa | 0,90 | g/l
        Urea | pend. |
        Creatinina | *2,70 | mg/dl
        Hepatograma |  |
          GOT | 37 | UI/l
          GPT | 28 | UI/l
          FAL | 112 | UI/l
          Bilirrubina total | pend. |
          Bilirrubina directa | 0,17 | mgr%
          Bilirrubina indirecta | pend. |
        Colesterol | 143 | mg/dl
        Triglicéridos | 165 | mg/dl
        GGT | 17 | U/l
        HbA1c | otro equipo |
        Orina completa | otro equipo |
        """;

    [Test]
    public void Build_Protocol167541_MatchesTheReferenceSheet()
    {
        ProtocolSheet sheet = ProtocolSheetBuilder.Build(Header, Protocol167541());

        Assert.That(Render(sheet), Is.EqualTo(ReferenceSheet.ReplaceLineEndings("\n")));
        Assert.That(sheet.PendingCount, Is.EqualTo(3));
        Assert.That(sheet.IsPartial, Is.True);
    }

    [Test]
    public void Build_SeveralResultsAndNoneChosen_PrintsPendingInsteadOfGuessing()
    {
        SheetDetermination urea = new("902", "Urea", null, DeterminationState.Received, [Value("40", "mg/dl"), Value("41", "mg/dl")]);

        ProtocolSheet sheet = ProtocolSheetBuilder.Build(Header, [urea]);

        Assert.That(sheet.Lines[0].Value, Is.EqualTo(ProtocolSheetBuilder.PendingText));
    }

    [Test]
    public void Build_DoubtfulValue_CarriesTheSingleMark()
    {
        SheetResult doubtful = new("40", "mg/dl", HasMark: false, IsDoubtful: true, IsChosen: false);
        SheetDetermination urea = new("902", "Urea", null, DeterminationState.Received, [doubtful]);

        ProtocolSheet sheet = ProtocolSheetBuilder.Build(Header, [urea]);

        Assert.That(sheet.Lines[0].Value, Is.EqualTo("*40"));
        Assert.That(sheet.IsPartial, Is.False);
    }

    [Test]
    public void Build_SameContentTwice_GivesTheSameFingerprint_AndAnEditChangesIt()
    {
        string first = ProtocolSheetBuilder.Build(Header, Protocol167541()).Fingerprint;
        string again = ProtocolSheetBuilder.Build(Header, Protocol167541()).Fingerprint;
        string edited = ProtocolSheetBuilder.Build(Header with { PatientName = "LEZANO ARTURO" }, Protocol167541()).Fingerprint;

        Assert.That(again, Is.EqualTo(first));
        Assert.That(edited, Is.Not.EqualTo(first));
    }

    private static List<SheetDetermination> Protocol167541()
    {
        return
        [
            Other("475", "Hemograma"),
            Received("412", "Glucosa", Value("0,90", "g/l")),
            new("902", "Urea", null, DeterminationState.Pending, []),
            Received("192", "Creatinina", new SheetResult("2,70", "mg/dl", HasMark: true, IsDoubtful: false, IsChosen: false)),
            PanelItem("GOT", DeterminationState.Received, Value("37", "UI/l")),
            PanelItem("GPT", DeterminationState.Received, Value("28", "UI/l")),
            PanelItem("FAL", DeterminationState.Received, Value("112", "UI/l")),
            PanelItem("Bilirrubina total", DeterminationState.Pending),
            PanelItem("Bilirrubina directa", DeterminationState.Received, Value("0,17", "mgr%")),
            PanelItem("Bilirrubina indirecta", DeterminationState.InReview, Value("0,50", "mgr%")),
            Received("101", "Colesterol", Value("143", "mg/dl")),
            Received("102", "Triglicéridos", Value("165", "mg/dl")),
            Received("103", "GGT", Value("17", "U/l")),
            Other("104", "HbA1c"),
            Other("105", "Orina completa"),
        ];
    }

    private static SheetResult Value(string value, string unit)
    {
        return new SheetResult(value, unit, HasMark: false, IsDoubtful: false, IsChosen: false);
    }

    private static SheetDetermination Received(string code, string name, SheetResult result)
    {
        return new SheetDetermination(code, name, null, DeterminationState.Received, [result]);
    }

    private static SheetDetermination Other(string code, string name)
    {
        return new SheetDetermination(code, name, null, DeterminationState.NotDoneByThisDevice, []);
    }

    private static SheetDetermination PanelItem(string item, DeterminationState state, params SheetResult[] results)
    {
        return new SheetDetermination("481", "Hepatograma", item, state, results);
    }

    private static string Render(ProtocolSheet sheet)
    {
        IEnumerable<string> lines = sheet.Lines.Select(line => (line.IsPanelItem ? "  " : "") + $"{line.Name} | {line.Value} | {line.Unit}".TrimEnd());
        return string.Join('\n', lines);
    }
}
