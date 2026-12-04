using LabMiddleware.Instruments.Bs200e.Parsing;

namespace LabMiddleware.Instruments.Bs200e.Tests;

/// <summary>
/// Lectura de campos por número (R7), con la numeración especial del MSH (doc 04 §4).
/// </summary>
[TestFixture]
public class Hl7SegmentTests
{
    [Test]
    public void GetField_InMsh_CountsTheSeparatorAsFieldOne()
    {
        Hl7Segment msh = Hl7Segment.Parse(@"MSH|^~\&|Mindray|BS-200E", '|');

        Assert.That(msh.GetField(1), Is.EqualTo("|"));
        Assert.That(msh.GetField(2), Is.EqualTo(@"^~\&"));
        Assert.That(msh.GetField(3), Is.EqualTo("Mindray"));
    }

    [Test]
    public void GetField_InOtherSegment_CountsFromTheName()
    {
        Hl7Segment obx = Hl7Segment.Parse("OBX|1|NM|873|GOT", '|');

        Assert.That(obx.GetField(1), Is.EqualTo("1"));
        Assert.That(obx.GetField(3), Is.EqualTo("873"));
    }

    [Test]
    public void GetField_BeyondTheLastField_IsEmpty()
    {
        Hl7Segment obx = Hl7Segment.Parse("OBX|1|NM", '|');

        Assert.That(obx.GetField(14), Is.Empty);
    }

    [Test]
    public void GetField_InMissingSegment_IsEmpty()
    {
        Hl7Segment missing = Hl7Segment.Missing('|');

        Assert.That(missing.GetField(5), Is.Empty);
    }

    [Test]
    public void GetField_Zero_Throws()
    {
        Hl7Segment obx = Hl7Segment.Parse("OBX|1", '|');

        Assert.That(() => obx.GetField(0), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [TestCase(@"MSH|^~\&|Mindray", '|')]
    [TestCase(@"MSH#^~\&#Mindray", '#')]
    public void ReadFieldSeparator_IsTheCharacterAfterMsh(string text, char expected)
    {
        Assert.That(Hl7Segment.ReadFieldSeparator(text), Is.EqualTo(expected));
    }

    [TestCase("PID|1")]
    [TestCase("MSH")]
    public void ReadFieldSeparator_WhenNotAnMsh_IsNull(string text)
    {
        Assert.That(Hl7Segment.ReadFieldSeparator(text), Is.Null);
    }
}
