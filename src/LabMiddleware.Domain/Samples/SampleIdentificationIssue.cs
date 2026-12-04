namespace LabMiddleware.Domain.Samples;

/// <summary>
/// Motivos por los que la identificación tipeada en el equipo no se puede usar sola y va a revisión.
/// </summary>
public enum SampleIdentificationIssue
{
    /// <summary>R20: el texto no empieza con un número.</summary>
    NoProtocol,

    /// <summary>D26: varios protocolos que no se pueden expandir con seguridad (por ejemplo, 167609/5).</summary>
    AmbiguousMultipleProtocols,

    /// <summary>Q22: hasta 3 protocolos es lo habitual; con más se expanden igual, pero se avisa.</summary>
    MoreThanThreeProtocols,

    /// <summary>D25 y Q21: aparece DIL, pero no con la forma DIL 1/N (con N de 2 en adelante).</summary>
    DilutionWithoutFactor,

    /// <summary>Doc 04 §4.1: una barra que no es de varios protocolos ni de DIL (por ejemplo, 167604 1/5).</summary>
    UnrecognizedSlash,
}
