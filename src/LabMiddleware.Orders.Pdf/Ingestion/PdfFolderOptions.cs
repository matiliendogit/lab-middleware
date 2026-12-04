namespace LabMiddleware.Orders.Pdf.Ingestion;

/// <summary>
/// Configuración del sondeo de la carpeta de PDF, sección <c>PdfFolder</c> de appsettings.
/// Las rutas dependen de la PC, así que van acá y no en el código (D29).
/// </summary>
public sealed class PdfFolderOptions
{
    public const string SectionName = "PdfFolder";

    /// <summary>Carpeta compartida donde el LIS deja los PDF. Solo se lee: nunca se mueve ni se borra nada (doc 05 §3).</summary>
    public string Folder { get; set; } = string.Empty;

    /// <summary>Carpeta local donde se guarda la copia de cada PDF leído (decisión de MATI, 03/12).</summary>
    public string CopyFolder { get; set; } = string.Empty;

    /// <summary>Cada cuánto se mira la carpeta (D17; doc 05 §3).</summary>
    public int PollIntervalSeconds { get; set; } = 10;

    /// <summary>Solo se leen los PDF modificados en estas últimas horas: no se relee el histórico del LIS (decisión de MATI, 03/12).</summary>
    public int MaxFileAgeHours { get; set; } = 48;

    /// <summary>Largo aceptado del número de protocolo (doc 05 §4). Hoy son 6 dígitos.</summary>
    public int ProtocolNumberMinDigits { get; set; } = 4;

    public int ProtocolNumberMaxDigits { get; set; } = 8;

    /// <summary>La carpeta compartida como ruta completa. Una ruta relativa se toma desde la carpeta del programa.</summary>
    public string ResolveFolder()
    {
        return Path.GetFullPath(Folder, AppContext.BaseDirectory);
    }

    /// <summary>La carpeta de copias como ruta completa. Una ruta relativa se toma desde la carpeta del programa.</summary>
    public string ResolveCopyFolder()
    {
        return Path.GetFullPath(CopyFolder, AppContext.BaseDirectory);
    }

    /// <summary>Devuelve qué está mal en la configuración, en texto para el registro. Vacío si está bien.</summary>
    public List<string> FindErrors()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(Folder))
        {
            errors.Add("PdfFolder:Folder no puede estar vacía.");
        }

        if (string.IsNullOrWhiteSpace(CopyFolder))
        {
            errors.Add("PdfFolder:CopyFolder no puede estar vacía.");
        }

        if (PollIntervalSeconds <= 0)
        {
            errors.Add("PdfFolder:PollIntervalSeconds tiene que ser positivo.");
        }

        if (MaxFileAgeHours <= 0)
        {
            errors.Add("PdfFolder:MaxFileAgeHours tiene que ser positivo.");
        }

        if (ProtocolNumberMinDigits <= 0 || ProtocolNumberMaxDigits < ProtocolNumberMinDigits)
        {
            errors.Add("PdfFolder:ProtocolNumberMinDigits y ProtocolNumberMaxDigits tienen que formar un rango válido.");
        }

        return errors;
    }
}
