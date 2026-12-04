using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>Cómo se conecta <see cref="LabDbContext"/>. Lo usan el Host, las migraciones y las pruebas, para que sea siempre igual.</summary>
public static class LabDbContextOptions
{
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
    {
        options.UseNpgsql(connectionString);

        // Nombres como en el doc 03: received_at, no "ReceivedAt" entre comillas.
        options.UseSnakeCaseNamingConvention();
    }

    public static DbContextOptions<LabDbContext> Create(string connectionString)
    {
        var builder = new DbContextOptionsBuilder<LabDbContext>();
        Configure(builder, connectionString);
        return builder.Options;
    }
}
