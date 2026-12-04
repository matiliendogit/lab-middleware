namespace LabMiddleware.Domain.Catalog;

/// <summary>
/// Una determinación del LIS: una práctica simple (412 GLUCOSA) o un ítem de un panel (GOT del 481 HEPATOGRAMA).
/// Los códigos son texto exacto: 015 no es 15 (regla 8 de CLAUDE.md).
/// </summary>
/// <param name="PracticeCode">Código de la práctica del LIS, como figura en el PDF del protocolo.</param>
/// <param name="PracticeName">Nombre de la práctica. Solo para mostrar: el cruce va por código.</param>
/// <param name="PanelItem">Nombre del ítem dentro del panel (GOT, BT); null en una práctica simple.</param>
public sealed record Determination(string PracticeCode, string PracticeName, string? PanelItem)
{
    public bool IsPanelItem => PanelItem is not null;
}
