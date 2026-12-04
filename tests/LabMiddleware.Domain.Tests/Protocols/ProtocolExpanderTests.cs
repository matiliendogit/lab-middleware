using LabMiddleware.Domain.Catalog;
using LabMiddleware.Domain.Protocols;

namespace LabMiddleware.Domain.Tests.Protocols;

/// <summary>De las prácticas pedidas a las determinaciones del protocolo virtual (doc 05 §5; doc 06 §8).</summary>
[TestFixture]
public class ProtocolExpanderTests
{
    private static readonly PracticeCatalog Practices = new(
    [
        new CatalogPractice("412", "GLUCOSA", PracticeKind.Simple, []),
        new CatalogPractice("168", "CLORO PLASMATICO", PracticeKind.Simple, []),
        new CatalogPractice("481", "HEPATOGRAMA", PracticeKind.Panel, ["GOT", "BT"]),
        new CatalogPractice("475", "HEMOGRAMA", PracticeKind.Panel, []),
        new CatalogPractice("001", "ACTO BIOQUIMICO", PracticeKind.Administrative, []),
    ]);

    // El equipo hace la glucosa y el GOT; no hace el BT (a propósito, para probar), ni el cloro, ni el hemograma.
    private static readonly TestCatalog Tests = new(
    [
        new MappedTest("412", "GLU", "biotecnica", TestKind.Measured, new Determination("412", "GLUCOSA", null), true, true),
        new MappedTest("873", "GOT", "biotecnica", TestKind.Measured, new Determination("481", "HEPATOGRAMA", "GOT"), true, true),
    ]);

    [Test]
    public void Expand_SimplePracticeThatTheDeviceDoes_IsOnePendingDetermination()
    {
        List<ExpandedDetermination> result = Expand(new RequestedPractice("412", "GLUCOSA"));

        Assert.That(result, Is.EqualTo(new[] { new ExpandedDetermination("412", "GLUCOSA", null, 1, DeterminationState.Pending) }));
    }

    [Test]
    public void Expand_Panel_GivesItsItemsInCatalogOrder()
    {
        List<ExpandedDetermination> result = Expand(new RequestedPractice("481", "HEPATOGRAMA"));

        Assert.That(result.Select(determination => determination.PanelItem), Is.EqualTo(new[] { "GOT", "BT" }));
        Assert.That(result.Select(determination => determination.State), Is.EqualTo(new[] { DeterminationState.Pending, DeterminationState.NotDoneByThisDevice }));
    }

    [Test]
    public void Expand_PracticeNoTestProduces_IsNotDoneByThisDevice()
    {
        // Doc 06 §8 y escenario 8 de doc 08 §2.3: el cloro lo hace otro equipo.
        List<ExpandedDetermination> result = Expand(new RequestedPractice("168", "CLORO PLASMATICO"));

        Assert.That(result.Single().State, Is.EqualTo(DeterminationState.NotDoneByThisDevice));
    }

    [Test]
    public void Expand_PanelWithoutKnownItems_IsOneDetermination()
    {
        List<ExpandedDetermination> result = Expand(new RequestedPractice("475", "HEMOGRAMA"));

        Assert.That(result.Single(), Is.EqualTo(new ExpandedDetermination("475", "HEMOGRAMA", null, 1, DeterminationState.NotDoneByThisDevice)));
    }

    [Test]
    public void Expand_AdministrativePractice_GivesNoDetermination()
    {
        List<ExpandedDetermination> result = Expand(new RequestedPractice("001", "ACTO BIOQUIMICO"));

        Assert.That(result, Is.Empty);
    }

    [Test]
    public void Expand_PracticeNotInTheCatalog_IsKeptAsUnknown()
    {
        // Doc 05 §6: no se descarta; se guarda con su texto y se avisa.
        List<ExpandedDetermination> result = Expand(new RequestedPractice("9999", "PRACTICA NUEVA"));

        Assert.That(result.Single(), Is.EqualTo(new ExpandedDetermination("9999", "PRACTICA NUEVA", null, 1, DeterminationState.UnknownPractice)));
    }

    [Test]
    public void Expand_SeveralPractices_NumbersTheDeterminationsInProtocolOrder()
    {
        List<ExpandedDetermination> result = Expand(
            new RequestedPractice("475", "HEMOGRAMA"),
            new RequestedPractice("001", "ACTO BIOQUIMICO"),
            new RequestedPractice("481", "HEPATOGRAMA"),
            new RequestedPractice("412", "GLUCOSA"));

        Assert.That(result.Select(determination => determination.Order), Is.EqualTo(new[] { 1, 2, 3, 4 }));
        Assert.That(result.Select(determination => determination.PracticeCode), Is.EqualTo(new[] { "475", "481", "481", "412" }));
    }

    private static List<ExpandedDetermination> Expand(params RequestedPractice[] practices)
    {
        return ProtocolExpander.Expand(practices, Practices, Tests);
    }
}
