using LabMiddleware.Domain.Samples;

namespace LabMiddleware.Domain.Tests;

/// <summary>
/// Lectura de la identificación tipeada en el equipo (PID-5): ejemplos de doc 04 §4.1 y
/// de los escenarios 17 a 19 de doc 08 §2.3.
/// </summary>
[TestFixture]
public class ProtocolNumberParserTests
{
    // Los protocolos esperados van separados por coma para poder escribirlos en el atributo.
    [TestCase("167604/5 PEREZ H12", "167604,167605", "PEREZ H12")]
    [TestCase("167599/600", "167599,167600", "")]
    [TestCase("167604/5/6", "167604,167605,167606", "")]
    [TestCase("167609/10", "167609,167610", "")]
    [TestCase("167604/5", "167604,167605", "")]
    [TestCase("900001 xx", "900001", "xx")]
    [TestCase("900001xx", "900001", "xx")]
    [TestCase("   167541 LEZANO", "167541", "LEZANO")]
    [TestCase("167541", "167541", "")]
    [TestCase("167541 DILLON", "167541", "DILLON")]
    public void Parse_ValidText_ReadsProtocolsAndExtraText(string text, string expectedProtocols, string expectedExtraText)
    {
        SampleIdentification identification = ProtocolNumberParser.Parse(text);

        Assert.That(identification.Protocols, Is.EqualTo(expectedProtocols.Split(',')));
        Assert.That(identification.ExtraText, Is.EqualTo(expectedExtraText));
    }

    [TestCase("167604/5 PEREZ H12")]
    [TestCase("167599/600")]
    [TestCase("900001xx")]
    [TestCase("167541 DIL 1/5")]
    [TestCase("167541 DILLON")]
    public void Parse_ValidText_DoesNotNeedReview(string text)
    {
        SampleIdentification identification = ProtocolNumberParser.Parse(text);

        Assert.That(identification.NeedsReview, Is.False);
    }

    [TestCase("167541 DIL 1/5", 5)]
    [TestCase("167541 DIL1/5", 5)]
    [TestCase("167541 dil  1 / 5", 5)]
    [TestCase("167541DIL 1/5", 5)]
    [TestCase("167604/5 DIL 1/10", 10)]
    public void Parse_Dilution_ProposesFactor(string text, int expectedFactor)
    {
        SampleIdentification identification = ProtocolNumberParser.Parse(text);

        Assert.That(identification.ProposedDilutionFactor, Is.EqualTo(expectedFactor));
    }

    [Test]
    public void Parse_Dilution_KeepsDilutionTextAndRemovesItFromExtraText()
    {
        SampleIdentification identification = ProtocolNumberParser.Parse("167541 LEZANO DIL 1/5");

        Assert.That(identification.DilutionText, Is.EqualTo("DIL 1/5"));
        Assert.That(identification.ExtraText, Is.EqualTo("LEZANO"));
    }

    [Test]
    public void Parse_MultipleProtocolsAndDilution_ReadsBoth()
    {
        SampleIdentification identification = ProtocolNumberParser.Parse("167604/5 DIL 1/5");

        Assert.That(identification.Protocols, Is.EqualTo(new[] { "167604", "167605" }));
        Assert.That(identification.ProposedDilutionFactor, Is.EqualTo(5));
    }

    [TestCase("PEREZ 900001", SampleIdentificationIssue.NoProtocol)]
    [TestCase("", SampleIdentificationIssue.NoProtocol)]
    [TestCase("167609/5", SampleIdentificationIssue.AmbiguousMultipleProtocols)]
    [TestCase("1676/16770", SampleIdentificationIssue.AmbiguousMultipleProtocols)]
    [TestCase("167604/5/6/7", SampleIdentificationIssue.MoreThanThreeProtocols)]
    [TestCase("167541 dil 1:5", SampleIdentificationIssue.DilutionWithoutFactor)]
    [TestCase("167541 DIL", SampleIdentificationIssue.DilutionWithoutFactor)]
    [TestCase("167541 DIL 1/0", SampleIdentificationIssue.DilutionWithoutFactor)]
    [TestCase("167541 DIL 1/1", SampleIdentificationIssue.DilutionWithoutFactor)]
    [TestCase("167604 1/5", SampleIdentificationIssue.UnrecognizedSlash)]
    [TestCase("167604/ PEREZ", SampleIdentificationIssue.UnrecognizedSlash)]
    public void Parse_TextThatNeedsReview_ReportsTheIssue(string text, SampleIdentificationIssue expectedIssue)
    {
        SampleIdentification identification = ProtocolNumberParser.Parse(text);

        Assert.That(identification.Issues, Is.EqualTo(new[] { expectedIssue }));
    }

    [TestCase("PEREZ 900001")]
    [TestCase("")]
    public void Parse_TextWithoutProtocol_HasNoProtocols(string text)
    {
        SampleIdentification identification = ProtocolNumberParser.Parse(text);

        Assert.That(identification.Protocols, Is.Empty);
    }

    [Test]
    public void Parse_AmbiguousMultipleProtocols_KeepsOnlyTheBaseNumber()
    {
        SampleIdentification identification = ProtocolNumberParser.Parse("167609/5");

        Assert.That(identification.Protocols, Is.EqualTo(new[] { "167609" }));
    }

    [Test]
    public void Parse_MoreThanThreeProtocols_StillExpandsThem()
    {
        SampleIdentification identification = ProtocolNumberParser.Parse("167604/5/6/7");

        Assert.That(identification.Protocols, Is.EqualTo(new[] { "167604", "167605", "167606", "167607" }));
    }

    [Test]
    public void Parse_InvalidDilution_HasNoFactor()
    {
        SampleIdentification identification = ProtocolNumberParser.Parse("167541 dil 1:5");

        Assert.That(identification.ProposedDilutionFactor, Is.Null);
    }

    [TestCase("  167604/5 PEREZ H12")]
    [TestCase("PEREZ 900001")]
    public void Parse_AnyText_KeepsTheFullTextAsReceived(string text)
    {
        SampleIdentification identification = ProtocolNumberParser.Parse(text);

        Assert.That(identification.Text, Is.EqualTo(text));
    }
}
