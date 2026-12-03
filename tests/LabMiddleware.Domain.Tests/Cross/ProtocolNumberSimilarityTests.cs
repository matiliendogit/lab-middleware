using LabMiddleware.Domain.Cross;

namespace LabMiddleware.Domain.Tests.Cross;

/// <summary>Los errores de tipeo que se sugieren (doc 06 §4).</summary>
[TestFixture]
public class ProtocolNumberSimilarityTests
{
    [TestCase("167542", "167541", TestName = "Un dígito distinto")]
    [TestCase("167514", "167541", TestName = "Dos vecinos invertidos")]
    [TestCase("176541", "167541", TestName = "Dos vecinos invertidos al principio")]
    [TestCase("1675411", "167541", TestName = "Un dígito de más")]
    [TestCase("16741", "167541", TestName = "Un dígito de menos")]
    public void AreSimilar_OneTypingMistake_IsTrue(string typed, string existing)
    {
        Assert.That(ProtocolNumberSimilarity.AreSimilar(typed, existing), Is.True);
    }

    [TestCase("167541", "167541", TestName = "El mismo número")]
    [TestCase("167552", "167541", TestName = "Dos dígitos distintos")]
    [TestCase("145761", "167541", TestName = "Dígitos invertidos que no son vecinos")]
    [TestCase("16754111", "167541", TestName = "Dos dígitos de más")]
    [TestCase("1675422", "167541", TestName = "Uno de más y otro distinto")]
    public void AreSimilar_NotOneTypingMistake_IsFalse(string typed, string existing)
    {
        Assert.That(ProtocolNumberSimilarity.AreSimilar(typed, existing), Is.False);
    }
}
