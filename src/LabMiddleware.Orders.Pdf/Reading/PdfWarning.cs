namespace LabMiddleware.Orders.Pdf.Reading;

/// <summary>Algo para mirar en un PDF que igual se aceptó (doc 05 §4).</summary>
public enum PdfWarning
{
    /// <summary>
    /// El nombre del archivo trae un número que no es el del protocolo. El nombre lo tipea una persona y no se
    /// usa como dato (doc 05 §1): solo se avisa.
    /// </summary>
    FileNameNumberMismatch,

    /// <summary>El PDF tiene más de una página. Se leen todas, en orden; no se vio un ejemplo real todavía.</summary>
    MultiplePages,

    /// <summary>Hay renglones después del primer separador que no son estudio ni subítem.</summary>
    UnrecognizedLines,
}
