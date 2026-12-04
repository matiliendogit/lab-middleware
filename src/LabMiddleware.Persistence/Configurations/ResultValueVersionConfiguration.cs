using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class ResultValueVersionConfiguration : IEntityTypeConfiguration<ResultValueVersion>
{
    public void Configure(EntityTypeBuilder<ResultValueVersion> version)
    {
        version.ToTable("result_value_version");

        // Escenario 11: si dos puestos guardan la misma versión a la vez, la base rechaza la segunda.
        version.HasIndex(v => new { v.ReceivedResultId, v.VersionNumber }).IsUnique();

        version.HasOne<ReceivedResult>().WithMany().HasForeignKey(v => v.ReceivedResultId).OnDelete(DeleteBehavior.Restrict);
    }
}
