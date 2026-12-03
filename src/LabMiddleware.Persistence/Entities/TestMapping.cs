using LabMiddleware.Domain.Catalog;

namespace LabMiddleware.Persistence.Entities;

/// <summary>
/// Una prueba del equipo y la determinación a la que va (R27; doc 03 <c>mapeo_prueba</c>; doc 09).
/// Varias filas (las variantes de reactivo) pueden ir a la misma determinación.
/// </summary>
public sealed class TestMapping
{
    public int Id { get; set; }

    public int DeviceId { get; set; }

    /// <summary>"Cód en LIS" del equipo, el que llega en OBX-3. Texto exacto, único por equipo.</summary>
    public required string TestCode { get; set; }

    public required string TestName { get; set; }

    /// <summary>Marca del reactivo (D22); null si no aplica. Nunca se deduce del código.</summary>
    public string? Variant { get; set; }

    public TestKind Kind { get; set; }

    public required string PracticeCode { get; set; }

    /// <summary>Ítem del panel; null si la práctica es simple.</summary>
    public string? PanelItem { get; set; }

    /// <summary>Falso si el código de la práctica se cargó por la regla general y no se vio en un protocolo (D28).</summary>
    public bool IsVerified { get; set; }

    /// <summary>Si la variante está en uso (D22).</summary>
    public bool IsActive { get; set; }
}
