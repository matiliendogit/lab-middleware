namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Una determinación dentro de un panel, por ejemplo GOT del 481 HEPATOGRAMA (doc 03 <c>practica_item</c>).
/// Solo los paneles tienen ítems: una práctica simple es su propia determinación.
/// </summary>
public sealed class LisPracticeItem
{
    public required string PracticeCode { get; set; }

    /// <summary>Con el nombre del equipo (BT, no BIL T; doc 03). Junto con la práctica, es la clave.</summary>
    public required string Name { get; set; }

    /// <summary>Orden dentro del panel, para la hoja (doc 07 §3.3).</summary>
    public int ItemOrder { get; set; }
}
