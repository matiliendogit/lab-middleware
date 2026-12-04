namespace LabMiddleware.Application.Results;

/// <summary>
/// Si el equipo diluyó y repitió la medición por su cuenta (P-D2, D33). Se guarda en <c>received_result</c>.
/// </summary>
public enum AutomaticDilution
{
    /// <summary>No se sabe. Es el valor de todos los resultados mientras P-D2 siga pendiente.</summary>
    Unknown,

    /// <summary>El mensaje trae una marca de dilución o repetición del equipo.</summary>
    Yes,

    /// <summary>El mensaje dice que no hubo dilución automática.</summary>
    No,
}
