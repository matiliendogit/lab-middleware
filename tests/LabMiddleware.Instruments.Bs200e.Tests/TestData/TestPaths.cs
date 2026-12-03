namespace LabMiddleware.Instruments.Bs200e.Tests.TestData;

/// <summary>
/// Ubica las carpetas de datos de prueba a partir de la raíz del repositorio.
/// </summary>
internal static class TestPaths
{
    private const string SolutionFileName = "LabMiddleware.slnx";
    private const string LocalDataFolderName = "datos-locales";

    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    /// <summary>Mocks sintéticos del BS-200E, versionados en git.</summary>
    public static string MocksFolder => Path.Combine(RepositoryRoot, "tests", "mocks", "bs200e");

    /// <summary>Datos reales, fuera de git (regla 11 de CLAUDE.md). Solo existe en la PC de MATI.</summary>
    public static string LocalDataFolder => Path.Combine(RepositoryRoot, LocalDataFolderName);

    /// <summary>
    /// Devuelve la ruta completa de un archivo de <c>datos-locales/</c>.
    /// Si la carpeta no existe (por ejemplo, en otra PC), saltea la prueba.
    /// Si la carpeta existe pero falta el archivo, la prueba falla al leerlo: es un dato incompleto.
    /// </summary>
    public static string GetLocalDataFile(string relativePath)
    {
        if (!Directory.Exists(LocalDataFolder))
        {
            Assert.Ignore($"No existe la carpeta {LocalDataFolderName}/: prueba salteada (ver tests/mocks/README.md).");
        }

        return Path.Combine(LocalDataFolder, relativePath);
    }

    /// <summary>Lee un mock de tests/mocks/bs200e.</summary>
    public static byte[] ReadMock(string fileName)
    {
        return File.ReadAllBytes(Path.Combine(MocksFolder, fileName));
    }

    /// <summary>Lee un archivo de datos-locales/bs200e, o saltea la prueba si no está la carpeta.</summary>
    public static byte[] ReadLocalBs200eFile(string fileName)
    {
        string path = GetLocalDataFile(Path.Combine("bs200e", fileName));
        return File.ReadAllBytes(path);
    }

    private static string FindRepositoryRoot()
    {
        // Las pruebas corren desde bin/Debug/net10.0: se sube carpeta por carpeta hasta encontrar la solución.
        DirectoryInfo? folder = new DirectoryInfo(AppContext.BaseDirectory);

        while (folder is not null)
        {
            string solutionPath = Path.Combine(folder.FullName, SolutionFileName);
            if (File.Exists(solutionPath))
            {
                return folder.FullName;
            }

            folder = folder.Parent;
        }

        throw new InvalidOperationException(
            $"No se encontró {SolutionFileName} subiendo desde {AppContext.BaseDirectory}.");
    }
}
