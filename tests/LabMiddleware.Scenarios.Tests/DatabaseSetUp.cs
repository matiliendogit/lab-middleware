namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// Una vez por corrida: prepara la base de los escenarios desde cero. Es otra base que la de
/// LabMiddleware.Persistence.Tests, porque `dotnet test` corre los proyectos de prueba en paralelo.
/// Si no hay base configurada en esta PC, todas las pruebas del proyecto se saltean.
/// </summary>
[SetUpFixture]
public class DatabaseSetUp
{
    private const string DatabaseName = "lab_middleware_test_scenarios";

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
