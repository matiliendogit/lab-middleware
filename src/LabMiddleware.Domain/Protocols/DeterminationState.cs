namespace LabMiddleware.Domain.Protocols;

/// <summary>Estado de una determinación pedida (doc 06 §8). En la hoja, todo lo que no es Received va como pendiente.</summary>
public enum DeterminationState
{
    /// <summary>La hace este equipo y todavía no tiene resultado.</summary>
    Pending,

    /// <summary>Tiene un resultado asignado (H8b).</summary>
    Received,

    /// <summary>Espera una decisión del operador: duplicado, dilución a confirmar, criterio no cumplido (H8b, H8c).</summary>
    InReview,

    /// <summary>Ninguna prueba del mapeo la produce: la hace otro equipo (D15; cloro 168, hemograma).</summary>
    NotDoneByThisDevice,

    /// <summary>La práctica no está en el catálogo: se guarda igual y se avisa para completarlo (doc 05 §6).</summary>
    UnknownPractice,
}
