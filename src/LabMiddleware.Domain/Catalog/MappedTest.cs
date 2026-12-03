namespace LabMiddleware.Domain.Catalog;

/// <summary>
/// Una prueba del equipo con su mapeo (R27; doc 03 <c>mapeo_prueba</c>; doc 09 §1).
/// </summary>
/// <param name="TestCode">"Cód en LIS" del equipo, el que llega en OBX-3. Texto exacto.</param>
/// <param name="TestName">Nombre en el equipo (GLU, UREA WIENER). Solo para mostrar.</param>
/// <param name="Variant">
/// Marca del reactivo (biotecnica, wiener, gt_lab), libre (D22). Null si no aplica, como en una calculada.
/// Sale siempre del mapeo, nunca del código.
/// </param>
/// <param name="Kind">Medida, calculada por el equipo, tipeada o "no se sabe".</param>
/// <param name="Determination">A qué determinación del LIS va. Varias variantes pueden ir a la misma.</param>
/// <param name="IsVerified">
/// Si el código de la determinación ya se vio en un protocolo real. Falso si se cargó por la regla general (D28).
/// </param>
/// <param name="IsActive">Si la variante está en uso (D22). Un resultado de una variante inactiva no se asigna solo.</param>
public sealed record MappedTest(
    string TestCode,
    string TestName,
    string? Variant,
    TestKind Kind,
    Determination Determination,
    bool IsVerified,
    bool IsActive);
