using LabMiddleware.Persistence.Configurations;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LabMiddleware.Persistence.Seed;

/// <summary>
/// Carga la semilla del catálogo desde la migración AddTestCatalog (decisión de MATI, 03/12): una sola vez,
/// con el rol dueño. Todas las variantes quedan activas hasta que la web (H10) permita cambiarlas.
/// </summary>
internal static class CatalogSeedInserter
{
    private const string SeededDeviceName = "BS-200E";

    public static void Insert(MigrationBuilder migrationBuilder, CatalogSeedData seed)
    {
        if (seed.Device != SeededDeviceName)
        {
            throw new InvalidOperationException($"La semilla es del equipo '{seed.Device}', pero la migración carga el {SeededDeviceName}.");
        }

        InsertPractices(migrationBuilder, seed.Practices);
        InsertPanelItems(migrationBuilder, seed.Practices);
        InsertTests(migrationBuilder, seed.Tests);
    }

    private static void InsertPractices(MigrationBuilder migrationBuilder, IReadOnlyList<SeedPractice> practices)
    {
        string[] columns = ["code", "name", "kind", "active"];

        foreach (SeedPractice practice in practices)
        {
            object[] values = [practice.Code, practice.Name, practice.Kind.ToString(), true];
            migrationBuilder.InsertData("lis_practice", columns, values);
        }
    }

    private static void InsertPanelItems(MigrationBuilder migrationBuilder, IReadOnlyList<SeedPractice> practices)
    {
        string[] columns = ["practice_code", "name", "item_order"];

        foreach (SeedPractice practice in practices)
        {
            if (practice.Items is null)
            {
                continue;
            }

            for (int index = 0; index < practice.Items.Count; index++)
            {
                object[] values = [practice.Code, practice.Items[index], index + 1];
                migrationBuilder.InsertData("lis_practice_item", columns, values);
            }
        }
    }

    private static void InsertTests(MigrationBuilder migrationBuilder, IReadOnlyList<SeedTest> tests)
    {
        string[] columns = ["device_id", "test_code", "test_name", "variant", "kind", "practice_code", "panel_item", "is_verified", "is_active"];

        foreach (SeedTest test in tests)
        {
            object?[] values =
            [
                DeviceConfiguration.Bs200eId,
                test.Code,
                test.Name,
                test.Variant,
                test.Kind.ToString(),
                test.Practice,
                test.Item,
                test.Verified,
                true,
            ];
            migrationBuilder.InsertData("test_mapping", columns, values);
        }
    }
}
