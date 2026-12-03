namespace LabMiddleware.Domain.Cross;

/// <summary>
/// Tipos de caso de revisión (doc 03 <c>caso_revision.tipo</c>). Los que dicen "sin asignar" son resultados que el
/// sistema no pudo asignar solo y para los que propone algo; el resto espera una decisión sobre algo dudoso.
/// </summary>
public enum ReviewCaseType
{
    // ---- Protocolos y PDF (H8a) ----

    /// <summary>El PDF no pasó la validación (doc 05 §4).</summary>
    PdfRejected,

    /// <summary>Se reimprimió un protocolo con otro pedido (doc 05 §6).</summary>
    ProtocolReprintedWithChanges,

    /// <summary>El protocolo pide prácticas que no están en el catálogo (doc 05 §6).</summary>
    UnknownPractice,

    // ---- Mensajes y muestras (H8b) ----

    /// <summary>Un mensaje del equipo que no se pudo interpretar (doc 04 §3).</summary>
    UninterpretableMessage,

    /// <summary>
    /// El PID-5 de la muestra no se puede usar solo: sin protocolo (R20), varios protocolos ambiguos (D26),
    /// barra no reconocida o dilución sin factor (D25). El motivo dice cuál.
    /// </summary>
    IdentificationToReview,

    /// <summary>Mismo número de muestra el mismo día con otra hora u otro PID-5 (R21).</summary>
    InconsistentGroup,

    // ---- Resultados (H8b) ----

    /// <summary>El valor no se pudo leer como número u otro problema del resultado (doc 06 §6.3).</summary>
    ResultWithParseIssues,

    /// <summary>Los mismos bytes que otro mensaje del mismo día: probable retransmisión, no repetición (doc 04 §4.4).</summary>
    RetransmissionProbable,

    /// <summary>Sin asignar: el código de prueba no está en el mapeo.</summary>
    UnknownTestCode,

    /// <summary>Sin asignar: la variante de reactivo está desactivada (D22).</summary>
    InactiveVariant,

    /// <summary>Sin asignar: el PID-5 trae varios protocolos (D26). Se propone cuál.</summary>
    SeveralProtocols,

    /// <summary>Sin asignar: el protocolo no apareció en el tiempo configurado (doc 06 §3).</summary>
    ProtocolNotFound,

    /// <summary>Sin asignar: el protocolo no pide esa determinación.</summary>
    TestNotRequested,

    /// <summary>Sin asignar: el texto extra del PID-5 no coincide con el paciente del PDF (D24; doc 06 §2.5).</summary>
    SurnameMismatch,

    // ---- Determinaciones (H8b) ----

    /// <summary>La determinación tiene más de un resultado (R18): el operador elige cuál va a la hoja.</summary>
    Duplicate,

    /// <summary>Resultado de una muestra con DIL 1/N: el factor está propuesto y falta confirmarlo (D25).</summary>
    DilutionToConfirm,

    /// <summary>La LDL calculada no cumple el criterio del laboratorio: medir la directa (doc 06 §6bis).</summary>
    LdlCriteriaNotMet,

    /// <summary>El calcio corregido no aplica porque la albúmina es 4 o más (doc 06 §6bis).</summary>
    CorrectedCalciumNotApplicable,

    /// <summary>No se pudo verificar el criterio de una calculada: falta el otro valor o viene en otra unidad.</summary>
    CalculatedCriteriaUnverifiable,

    // ---- Ediciones (H9a) ----

    /// <summary>Se editó un operando después de que el equipo calculó esta determinación (doc 06 §6bis).</summary>
    OperandModified,

    /// <summary>Sin asignar: el operador lo desasignó (doc 06 §4). El cruce no lo vuelve a asignar solo.</summary>
    UnassignedByOperator,
}
