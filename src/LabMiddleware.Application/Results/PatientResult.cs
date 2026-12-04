namespace LabMiddleware.Application.Results;

/// <summary>
/// Un resultado de paciente: los datos de la muestra (PID y OBR) más un OBX. Es el resultado normalizado
/// del doc 02 §3.1: lo produce el adaptador y lo guarda la persistencia, sin que una conozca a la otra.
/// Los nombres siguen las columnas de <c>received_result</c> (doc 03); el campo HL7 del BS-200E va en cada comentario.
/// Todo se guarda como texto, tal como llegó; solo el valor y la hora de la muestra se convierten además.
/// </summary>
public sealed record PatientResult
{
    /// <summary>PID-5: lo tipeado en "Pacient". El protocolo se lee aparte, en el dominio.</summary>
    public required string SampleIdentificationText { get; init; }

    /// <summary>OBR-2: lo tipeado en "Cód bar".</summary>
    public required string BarcodeText { get; init; }

    /// <summary>OBR-3: número de muestra en el equipo.</summary>
    public required string SampleNumber { get; init; }

    /// <summary>OBR-5: Y es urgente (R31).</summary>
    public required bool IsUrgent { get; init; }

    /// <summary>OBR-7: hora de la muestra con el reloj del equipo, como texto.</summary>
    public required string SampleTimeText { get; init; }

    /// <summary>OBR-7 convertida; null si vino vacía o no es una hora válida.</summary>
    public required DateTime? SampleTime { get; init; }

    /// <summary>OBR-15: tipo de muestra, por ejemplo "Suero".</summary>
    public required string SampleType { get; init; }

    /// <summary>OBX-2: NM numérico, ST texto.</summary>
    public required string ValueType { get; init; }

    /// <summary>OBX-3: código de la prueba ("Cód en LIS"), como texto exacto: 015 no es 15.</summary>
    public required string TestCode { get; init; }

    /// <summary>OBX-4: nombre corto de la prueba. Solo para mostrar.</summary>
    public required string TestName { get; init; }

    /// <summary>OBX-5: el valor tal como llegó (R23).</summary>
    public required string ValueText { get; init; }

    /// <summary>OBX-5 convertido a decimal exacto si OBX-2 = NM (R23, R24); null si no es número.</summary>
    public required decimal? ValueDecimal { get; init; }

    /// <summary>OBX-6: unidad configurada en el equipo.</summary>
    public required string Unit { get; init; }

    /// <summary>OBX-7: rango de referencia ("-" sin rango cargado).</summary>
    public required string ReferenceRange { get; init; }

    /// <summary>OBX-8: marca del resultado.</summary>
    public required string Flag { get; init; }

    /// <summary>OBX-11: estado del resultado (F, final).</summary>
    public required string ResultStatus { get; init; }

    /// <summary>OBX-13: "resultado original" según el manual.</summary>
    public required string OriginalResultText { get; init; }

    /// <summary>OBX-14: hora del resultado, como texto (igual a OBR-7 en lo observado).</summary>
    public required string ResultTimeText { get; init; }

    /// <summary>Si el equipo diluyó por su cuenta. Hoy siempre "no se sabe" (P-D2, D33).</summary>
    public required AutomaticDilution AutomaticDilution { get; init; }

    /// <summary>Lo que no se entendió. Vacío si todo estuvo bien; si no, el resultado va a revisión.</summary>
    public required IReadOnlyList<ParseIssue> Issues { get; init; }
}
