namespace LabMiddleware.Scenarios.Tests;

/// <summary>
/// El contrato de la API se versiona en <c>api/openapi.json</c> (CLAUDE.md): de ahí salen los tipos del front (K29).
/// Si la API cambió, la prueba reescribe el archivo y falla, para que el cambio se vea en el commit.
/// </summary>
[TestFixture]
public class ApiContractTests
{
    [Test]
    public async Task OpenApi_MatchesTheCommittedContract()
    {
        await using var api = new ApiTestHost();
        using HttpClient client = api.CreateClient();
        string current = Normalize(await client.GetStringAsync("/openapi/v1.json"));

        string path = Path.Combine(TestPaths.RepositoryRoot, "api", "openapi.json");
        string committed = File.Exists(path) ? Normalize(await File.ReadAllTextAsync(path)) : "";

        if (current != committed)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, current);
            Assert.Fail("Cambió la API: se actualizó api/openapi.json. Revisarlo, commitearlo y regenerar los tipos del front (npm run gen:api).");
        }
    }

    private static string Normalize(string json)
    {
        return json.Replace("\r\n", "\n").TrimEnd() + "\n";
    }
}
