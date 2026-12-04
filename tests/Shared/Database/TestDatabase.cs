using System.Text.Json;
using LabMiddleware.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LabMiddleware.TestSupport;

/// <summary>Cadenas de conexión de una base de prueba, una por rol (doc 03 §1).</summary>
internal sealed record TestConnections(string Owner, string App, string Purge);

/// <summary>
/// Base PostgreSQL para las pruebas de categoría <see cref="Category"/>. Las cadenas salen de
/// <c>database.local.json</c>, en la raíz del repositorio y fuera de git. Si el archivo no está (otra PC),
/// las pruebas se saltean; si está y la base no responde, fallan.
/// </summary>
internal static class TestDatabase
{
    public const string Category = "BaseDeDatos";

    private const string ConfigFileName = "database.local.json";
    private const string TestSection = "test";

    /// <summary>Las cadenas de la sección "test", apuntando a <paramref name="databaseName"/>.</summary>
    public static TestConnections GetConnections(string databaseName)
    {
        string configPath = Path.Combine(TestPaths.RepositoryRoot, ConfigFileName);
        if (!File.Exists(configPath))
        {
            Assert.Ignore($"No existe {ConfigFileName}: pruebas de base salteadas (ver CLAUDE.md, Entorno).");
        }

        using JsonDocument config = JsonDocument.Parse(File.ReadAllText(configPath));
        JsonElement test = config.RootElement.GetProperty(TestSection);

        return new TestConnections(
            WithDatabase(test.GetProperty("owner").GetString()!, databaseName),
            WithDatabase(test.GetProperty("app").GetString()!, databaseName),
            WithDatabase(test.GetProperty("purge").GetString()!, databaseName));
    }

    /// <summary>Deshace todas las migraciones y las vuelve a aplicar: base limpia y prueba de que se pueden revertir.</summary>
    public static async Task RecreateSchemaAsync(TestConnections connections)
    {
        await using var db = new LabDbContext(LabDbContextOptions.Create(connections.Owner));
        IMigrator migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync(Migration.InitialDatabase);
        await migrator.MigrateAsync();
    }

    /// <summary>Vacía las tablas con datos recibidos (no <c>device</c> ni el catálogo, que son configuración de las migraciones).</summary>
    public static async Task EmptyTablesAsync(TestConnections connections)
    {
        await using var db = new LabDbContext(LabDbContextOptions.Create(connections.Owner));
        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE protocol_print, audit_event, result_value_version, review_case, result_assignment, sample_result, device_sample, protocol_document, protocol_determination, protocol, received_result, received_quality_control, raw_message, device_connection, pdf_document RESTART IDENTITY;");
    }

    /// <summary>Un contexto conectado con el rol indicado, para leer lo guardado.</summary>
    public static LabDbContext CreateContext(string connectionString)
    {
        return new LabDbContext(LabDbContextOptions.Create(connectionString));
    }

    private static string WithDatabase(string connectionString, string databaseName)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString) { Database = databaseName };
        return builder.ConnectionString;
    }
}
