using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabMiddleware.Persistence.Configurations;

internal sealed class ResultAssignmentConfiguration : IEntityTypeConfiguration<ResultAssignment>
{
    public void Configure(EntityTypeBuilder<ResultAssignment> assignment)
    {
        assignment.ToTable("result_assignment");

        // Doc 03: una sola asignación vigente por resultado.
        assignment.HasIndex(a => a.ReceivedResultId).IsUnique().HasFilter("is_current");

        // El cruce busca los resultados de cada determinación.
        assignment.HasIndex(a => a.ProtocolDeterminationId);

        assignment.Property(a => a.Origin).HasConversion<string>();

        assignment.HasOne<ReceivedResult>().WithMany().HasForeignKey(a => a.ReceivedResultId).OnDelete(DeleteBehavior.Restrict);
        assignment.HasOne<ProtocolDetermination>().WithMany().HasForeignKey(a => a.ProtocolDeterminationId).OnDelete(DeleteBehavior.Restrict);
    }
}
