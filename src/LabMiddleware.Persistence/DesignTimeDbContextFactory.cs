using Microsoft.EntityFrameworkCore.Design;

namespace LabMiddleware.Persistence;

/// <summary>
/// Lo usa `dotnet ef` para generar migraciones sin arrancar el Host. Esta cadena no se usa para conectarse:
/// las migraciones se aplican pasando la del rol dueño con <c>--connection</c> (ver CLAUDE.md).
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<LabDbContext>
{
    private const string PlaceholderConnection = "Host=localhost;Database=lab_middleware;Username=lab_owner";

    public LabDbContext CreateDbContext(string[] args)
    {
        return new LabDbContext(LabDbContextOptions.Create(PlaceholderConnection));
    }
}
