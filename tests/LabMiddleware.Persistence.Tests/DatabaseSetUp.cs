namespace LabMiddleware.Persistence.Tests;

/// <summary>
/// Una vez por corrida: busca la base de prueba y le vuelve a aplicar las migraciones desde cero.
/// Si no hay base configurada en esta PC, todas las pruebas del proyecto se saltean.
/// </summary>
[SetUpFixture]
public class DatabaseSetUp
{
    private const string DatabaseName = "lab_middleware_test";

    private static TestConnections? _connections;

    internal static TestConnections Connections =>
        _connections ?? throw new InvalidOperationException("La base de prueba todavía no se preparó.");

    [OneTimeSetUp]
    public async Task PrepareDatabaseAsync()
    {
        TestConnections connections = TestDatabase.GetConnections(DatabaseName);
        await TestDatabase.RecreateSchemaAsync(connections);
        _connections = connections;
    }
}
