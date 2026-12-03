using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabMiddleware.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMappingDecimals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "decimals",
                table: "test_mapping",
                type: "integer",
                nullable: true);

            // Decisión de MATI (03/12): los decimales que muestran los informes del LIS (doc 05 §8), con sus variantes.
            // El resto queda nulo: se muestra como lo manda el equipo hasta que el laboratorio los cargue (P-D4).
            migrationBuilder.Sql("UPDATE test_mapping SET decimals = 2 WHERE test_code IN ('412', '902', '9021', '192', '1922', '1101', '1106', '1102', '1103', '1104');");
            migrationBuilder.Sql("UPDATE test_mapping SET decimals = 0 WHERE test_code IN ('873', '874', '357', '174', '876', '8761', '420');");

            // H10: desde la configuración se cambian solo la variante activa (D22) y los decimales (R25).
            migrationBuilder.Sql($"GRANT UPDATE (is_active, decimals) ON test_mapping TO {DatabaseRoles.Application};");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "decimals",
                table: "test_mapping");
        }
    }
}
