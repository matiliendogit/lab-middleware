namespace LabMiddleware.Orders.Pdf.Reading;

/// <summary>
/// Por qué un PDF no se aceptó como protocolo (validación estricta, doc 05 §4). Un PDF rechazado no crea un
/// protocolo a medias: queda guardado con su motivo para revisión.
/// </summary>
public enum PdfRejectionReason
{
    /// <summary>No se pudo abrir como PDF: dañado, a medio copiar o no es un PDF.</summary>
    Unreadable,

    /// <summary>Falta el rótulo "ANALISIS N0:" o su valor.</summary>
    MissingProtocolNumber,

    /// <summary>El número no es solo dígitos o no tiene el largo configurado (hoy 4 a 8).</summary>
    InvalidProtocolNumber,

    /// <summary>Falta el rótulo "FECHA:" o su valor.</summary>
    MissingDate,

    /// <summary>La fecha no es una fecha día/mes/año válida (con o sin cero adelante).</summary>
    InvalidDate,

    /// <summary>La fecha es posterior a hoy, según el reloj del host.</summary>
    FutureDate,

    /// <summary>Falta el paciente.</summary>
    MissingPatient,

    /// <summary>No hay ningún renglón de estudio con código.</summary>
    NoStudies,
}
