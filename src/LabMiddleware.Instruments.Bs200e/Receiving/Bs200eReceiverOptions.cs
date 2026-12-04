using System.Net;

namespace LabMiddleware.Instruments.Bs200e.Receiving;

/// <summary>
/// Configuración del receptor del BS-200E, sección <c>Bs200e</c> de appsettings.
/// Todo lo que depende de la PC va acá y no en el código (D29).
/// </summary>
public sealed class Bs200eReceiverOptions
{
    public const string SectionName = "Bs200e";

    /// <summary>Propuesta del doc 04 §2.1: 64 KB, más de 200 veces un mensaje real (~300 bytes).</summary>
    public const int DefaultMaxMessageSize = 64 * 1024;

    private const int HighestPort = 65535;

    /// <summary>IP local donde escucha: "0.0.0.0" en todas las placas, o una IP de la PC.</summary>
    public string ListenAddress { get; set; } = string.Empty;

    /// <summary>Puerto donde escucha (hoy 5150, R1). 0 elige uno libre: solo para pruebas.</summary>
    public int? ListenPort { get; set; }

    /// <summary>IP desde las que se aceptan conexiones (R1). Cualquier otra se cierra en el acto.</summary>
    public List<string> AllowedAddresses { get; set; } = [];

    /// <summary>Tamaño máximo de un mensaje con su marco (doc 04 §2.1).</summary>
    public int MaxMessageSize { get; set; } = DefaultMaxMessageSize;

    /// <summary>Carpeta del diario, en disco local. Si es relativa, se toma desde la carpeta del programa.</summary>
    public string JournalFolder { get; set; } = string.Empty;

    /// <summary>
    /// La carpeta del diario como ruta completa. Una ruta relativa se toma desde la carpeta del programa,
    /// nunca desde el directorio actual. La usan el receptor y la ingesta, para que lean y escriban la misma.
    /// </summary>
    public string ResolveJournalFolder()
    {
        return Path.GetFullPath(JournalFolder, AppContext.BaseDirectory);
    }

    /// <summary>Devuelve qué está mal en la configuración, en texto para el registro. Vacío si está bien.</summary>
    public List<string> FindErrors()
    {
        var errors = new List<string>();

        if (!IPAddress.TryParse(ListenAddress, out _))
        {
            errors.Add($"Bs200e:ListenAddress no es una IP válida: '{ListenAddress}'.");
        }

        if (ListenPort is null || ListenPort < 0 || ListenPort > HighestPort)
        {
            errors.Add($"Bs200e:ListenPort tiene que estar entre 0 y {HighestPort}.");
        }

        if (AllowedAddresses.Count == 0)
        {
            errors.Add("Bs200e:AllowedAddresses no puede estar vacía: no se aceptaría ninguna conexión.");
        }

        foreach (string address in AllowedAddresses)
        {
            if (!IPAddress.TryParse(address, out _))
            {
                errors.Add($"Bs200e:AllowedAddresses tiene una IP inválida: '{address}'.");
            }
        }

        if (MaxMessageSize <= 0)
        {
            errors.Add("Bs200e:MaxMessageSize tiene que ser positivo.");
        }

        if (string.IsNullOrWhiteSpace(JournalFolder))
        {
            errors.Add("Bs200e:JournalFolder no puede estar vacía.");
        }

        return errors;
    }
}
