using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>
/// La base del middleware en PostgreSQL (D3). Por ahora, solo la capa inmutable (doc 03 §3);
/// las tablas de la interpretación llegan con los hitos que las usan.
/// </summary>
public sealed class LabDbContext(DbContextOptions<LabDbContext> options) : DbContext(options)
{
    public DbSet<Device> Devices => Set<Device>();

    public DbSet<DeviceConnection> Connections => Set<DeviceConnection>();

    public DbSet<RawMessage> RawMessages => Set<RawMessage>();

    public DbSet<ReceivedResult> ReceivedResults => Set<ReceivedResult>();

    public DbSet<ReceivedQualityControl> ReceivedQualityControls => Set<ReceivedQualityControl>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Una clase por tabla, en Configurations/.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LabDbContext).Assembly);
    }
}
