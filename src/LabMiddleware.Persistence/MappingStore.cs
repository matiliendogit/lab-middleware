using LabMiddleware.Application.Editing;
using LabMiddleware.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LabMiddleware.Persistence;

/// <summary>
/// La configuración del mapeo desde la web (doc 07 §2.6): qué variante está activa (D22) y con cuántos decimales se
/// muestra cada prueba (R25). Cada cambio queda en auditoría y no toca resultados ya asignados (doc 06 §6bis).
/// </summary>
public sealed class MappingStore(IDbContextFactory<LabDbContext> contextFactory, TimeProvider timeProvider)
{
    /// <summary>Ninguna prueba del laboratorio se informa con más decimales que esto.</summary>
    public const int MaximumDecimals = 6;

    private const string MappingEntity = "TestMapping";

    public async Task<IReadOnlyList<TestMapping>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.TestMappings.AsNoTracking().OrderBy(m => m.Id).ToListAsync(cancellationToken);
    }

    public async Task<EditOutcome> UpdateAsync(string testCode, bool isActive, int? decimals, OperatorContext who, CancellationToken cancellationToken)
    {
        if (decimals is < 0 or > MaximumDecimals)
        {
            return EditOutcome.Rejected($"Los decimales van de 0 a {MaximumDecimals}.");
        }

        await using LabDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        TestMapping? mapping = await db.TestMappings.SingleOrDefaultAsync(m => m.TestCode == testCode, cancellationToken);
        if (mapping is null)
        {
            return EditOutcome.Rejected($"El código de prueba {testCode} no está en el mapeo.");
        }

        var before = new { mapping.IsActive, mapping.Decimals };
        mapping.IsActive = isActive;
        mapping.Decimals = decimals;

        var entry = new AuditEntry("UpdateMapping", MappingEntity, mapping.Id, before, new { IsActive = isActive, Decimals = decimals });
        db.AuditEvents.Add(AuditEvents.Create(entry, who, timeProvider.GetUtcNow()));

        // Un solo SaveChanges: el cambio y su auditoría quedan juntos.
        await db.SaveChangesAsync(cancellationToken);
        return EditOutcome.Applied([]);
    }
}
