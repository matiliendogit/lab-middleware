using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using LabMiddleware.Domain.Catalog;

namespace LabMiddleware.Persistence.Seed;

/// <summary>Una práctica del LIS en la semilla. <paramref name="Items"/> solo en los paneles, en el orden del catálogo.</summary>
public sealed record SeedPractice(string Code, string Name, PracticeKind Kind, IReadOnlyList<string>? Items = null);

/// <summary>Una prueba del equipo en la semilla (una fila del doc 09 §1). <paramref name="Item"/> solo si va a un panel.</summary>
public sealed record SeedTest(
    string Code,
    string Name,
    string? Variant,
    TestKind Kind,
    string Practice,
    bool Verified,
    string? Item = null);

/// <summary>El contenido de <c>Seed/bs200e-catalog.json</c>.</summary>
public sealed record CatalogSeedData(
    string Description,
    string Device,
    IReadOnlyList<SeedPractice> Practices,
    IReadOnlyList<SeedTest> Tests);

/// <summary>
/// Lee la semilla del catálogo y del mapeo (decisión de MATI, 03/12: JSON en git, la carga la migración).
/// La valida antes de devolverla: una semilla con errores no se carga a medias.
/// </summary>
public static class CatalogSeed
{
    private const string ResourceName = "bs200e-catalog.json";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    public static CatalogSeedData Load()
    {
        CatalogSeedData seed = ReadEmbeddedFile();

        List<string> errors = FindErrors(seed);
        if (errors.Count > 0)
        {
            throw new InvalidOperationException("La semilla del catálogo tiene errores: " + string.Join(" ", errors));
        }

        return seed;
    }

    private static CatalogSeedData ReadEmbeddedFile()
    {
        Assembly assembly = typeof(CatalogSeed).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"No se encontró el recurso {ResourceName} en {assembly.GetName().Name}.");

        return JsonSerializer.Deserialize<CatalogSeedData>(stream, Options)
            ?? throw new InvalidOperationException($"{ResourceName} está vacío.");
    }

    /// <summary>Lo que está mal en la semilla, en texto. Vacío si está bien.</summary>
    public static List<string> FindErrors(CatalogSeedData seed)
    {
        var errors = new List<string>();
        var practicesByCode = new Dictionary<string, SeedPractice>(StringComparer.Ordinal);

        foreach (SeedPractice practice in seed.Practices)
        {
            if (!practicesByCode.TryAdd(practice.Code, practice))
            {
                errors.Add($"La práctica {practice.Code} está repetida.");
            }

            if (practice.Kind != PracticeKind.Panel && practice.Items is not null)
            {
                errors.Add($"La práctica {practice.Code} tiene ítems pero no es un panel.");
            }
        }

        var testCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (SeedTest test in seed.Tests)
        {
            if (!testCodes.Add(test.Code))
            {
                errors.Add($"La prueba {test.Code} está repetida.");
            }

            string? destinationError = FindDestinationError(test, practicesByCode);
            if (destinationError is not null)
            {
                errors.Add(destinationError);
            }
        }

        return errors;
    }

    /// <summary>Una prueba va a una práctica simple, o a un ítem existente de un panel. Nunca a una administrativa.</summary>
    private static string? FindDestinationError(SeedTest test, Dictionary<string, SeedPractice> practicesByCode)
    {
        if (!practicesByCode.TryGetValue(test.Practice, out SeedPractice? practice))
        {
            return $"La prueba {test.Code} va a la práctica {test.Practice}, que no está en el catálogo.";
        }

        switch (practice.Kind)
        {
            case PracticeKind.Simple:
                return test.Item is null ? null : $"La prueba {test.Code} indica un ítem, pero {practice.Code} no es un panel.";
            case PracticeKind.Panel:
                bool itemExists = test.Item is not null && practice.Items is not null && practice.Items.Contains(test.Item);
                return itemExists ? null : $"La prueba {test.Code} va al panel {practice.Code} con un ítem que no existe: '{test.Item}'.";
            default:
                return $"La prueba {test.Code} va a la práctica administrativa {practice.Code}.";
        }
    }
}
