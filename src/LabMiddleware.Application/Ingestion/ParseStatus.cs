namespace LabMiddleware.Application.Ingestion;

/// <summary>Cómo salió la interpretación de un registro del diario (columna <c>raw_message.parse_status</c>).</summary>
public enum ParseStatus
{
    /// <summary>Se interpretó. Algún resultado puede tener problemas propios (sus <c>parse_issues</c>).</summary>
    Ok,

    /// <summary>No se pudo interpretar. El motivo va en <c>parse_error</c> y los bytes quedan guardados igual.</summary>
    Error,

    /// <summary>No es un mensaje: es un pedazo fuera de marco o cortado (doc 04 §2.1). No hay nada que interpretar.</summary>
    NotApplicable,
}
