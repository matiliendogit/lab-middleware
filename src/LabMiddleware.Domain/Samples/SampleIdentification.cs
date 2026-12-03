namespace LabMiddleware.Domain.Samples;

/// <summary>
/// Lo que el personal tipeó para identificar la muestra (en el BS-200E, PID-5), ya descompuesto (doc 04 §4.1).
/// </summary>
/// <param name="Text">El texto completo, tal como llegó. Se conserva siempre (R19, R32).</param>
/// <param name="Protocols">
/// Números de protocolo, como texto. Uno en el caso normal, varios si se tipeó 167604/5 (D26).
/// Vacío si el texto no empieza con un número.
/// </param>
/// <param name="DilutionText">El "DIL 1/N" tal como vino, o null si no hay.</param>
/// <param name="ProposedDilutionFactor">
/// El N de "DIL 1/N". Es solo una propuesta: no se aplica hasta que el operador lo confirma (D25).
/// </param>
/// <param name="ExtraText">Lo que queda sin protocolo ni dilución: apellido, iniciales, habitación.</param>
/// <param name="Issues">Motivos para mandar a revisión. Vacío si se entendió todo.</param>
public sealed record SampleIdentification(
    string Text,
    IReadOnlyList<string> Protocols,
    string? DilutionText,
    int? ProposedDilutionFactor,
    string ExtraText,
    IReadOnlyList<SampleIdentificationIssue> Issues)
{
    public bool NeedsReview => Issues.Count > 0;
}
