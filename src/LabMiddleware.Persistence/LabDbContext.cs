using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>
/// La base del middleware en PostgreSQL (D3). Por ahora, la capa inmutable (doc 03 §3) y el catálogo y mapeo (H6);
/// las tablas de la interpretación llegan con los hitos que las usan.
/// </summary>
public sealed class LabDbContext(DbContextOptions<LabDbContext> options) : DbContext(options)
{
    public DbSet<Device> Devices => Set<Device>();

    public DbSet<DeviceConnection> Connections => Set<DeviceConnection>();

    public DbSet<RawMessage> RawMessages => Set<RawMessage>();

    public DbSet<ReceivedResult> ReceivedResults => Set<ReceivedResult>();

    public DbSet<ReceivedQualityControl> ReceivedQualityControls => Set<ReceivedQualityControl>();

    public DbSet<LisPractice> LisPractices => Set<LisPractice>();

    public DbSet<LisPracticeItem> LisPracticeItems => Set<LisPracticeItem>();

    public DbSet<TestMapping> TestMappings => Set<TestMapping>();

    public DbSet<PdfDocument> PdfDocuments => Set<PdfDocument>();

    public DbSet<Protocol> Protocols => Set<Protocol>();

    public DbSet<ProtocolDetermination> ProtocolDeterminations => Set<ProtocolDetermination>();

    public DbSet<ProtocolDocument> ProtocolDocuments => Set<ProtocolDocument>();

    public DbSet<ReviewCase> ReviewCases => Set<ReviewCase>();

    public DbSet<DeviceSample> DeviceSamples => Set<DeviceSample>();

    public DbSet<SampleResult> SampleResults => Set<SampleResult>();

    public DbSet<ResultAssignment> ResultAssignments => Set<ResultAssignment>();

    public DbSet<ResultValueVersion> ResultValueVersions => Set<ResultValueVersion>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public DbSet<ProtocolPrint> ProtocolPrints => Set<ProtocolPrint>();

    /// <summary>El id de un equipo de la tabla <c>device</c>. Si no está, es un error de configuración.</summary>
    public async Task<int> GetDeviceIdAsync(string deviceName, CancellationToken cancellationToken)
    {
        Device? device = await Devices.SingleOrDefaultAsync(d => d.Name == deviceName, cancellationToken);
        if (device is null)
        {
            throw new InvalidOperationException($"El equipo '{deviceName}' no está en la tabla device.");
        }

        return device.Id;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Una clase por tabla, en Configurations/.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LabDbContext).Assembly);
    }
}
