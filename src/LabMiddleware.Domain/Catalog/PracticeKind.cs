namespace LabMiddleware.Domain.Catalog;

/// <summary>Qué es una práctica del LIS (doc 05 §5).</summary>
public enum PracticeKind
{
    /// <summary>Una sola determinación, por ejemplo 412 GLUCOSA.</summary>
    Simple,

    /// <summary>Agrupa varias determinaciones, por ejemplo 481 HEPATOGRAMA. Se expande por catálogo.</summary>
    Panel,

    /// <summary>No es una determinación, por ejemplo 001 ACTO BIOQUIMICO. No va a la hoja.</summary>
    Administrative,
}
