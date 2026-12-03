using LabMiddleware.Persistence.Seed;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LabMiddleware.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTestCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lis_practice",
                columns: table => new
                {
                    code = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lis_practice", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "lis_practice_item",
                columns: table => new
                {
                    practice_code = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    item_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lis_practice_item", x => new { x.practice_code, x.name });
                    table.ForeignKey(
                        name: "fk_lis_practice_item_lis_practice_practice_code",
                        column: x => x.practice_code,
                        principalTable: "lis_practice",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "test_mapping",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    device_id = table.Column<int>(type: "integer", nullable: false),
                    test_code = table.Column<string>(type: "text", nullable: false),
                    test_name = table.Column<string>(type: "text", nullable: false),
                    variant = table.Column<string>(type: "text", nullable: true),
                    kind = table.Column<string>(type: "text", nullable: false),
                    practice_code = table.Column<string>(type: "text", nullable: false),
                    panel_item = table.Column<string>(type: "text", nullable: true),
                    is_verified = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_test_mapping", x => x.id);
                    table.ForeignKey(
                        name: "fk_test_mapping_device_device_id",
                        column: x => x.device_id,
                        principalTable: "device",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_test_mapping_lis_practice_item_practice_code_panel_item",
                        columns: x => new { x.practice_code, x.panel_item },
                        principalTable: "lis_practice_item",
                        principalColumns: new[] { "practice_code", "name" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_test_mapping_lis_practice_practice_code",
                        column: x => x.practice_code,
                        principalTable: "lis_practice",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_test_mapping_device_id_test_code",
                table: "test_mapping",
                columns: new[] { "device_id", "test_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_test_mapping_practice_code_panel_item",
                table: "test_mapping",
                columns: new[] { "practice_code", "panel_item" });

            // Decisión de MATI (03/12): la semilla (Seed/bs200e-catalog.json) la carga esta migración, una sola vez.
            CatalogSeedInserter.Insert(migrationBuilder, CatalogSeed.Load());

            // Por ahora el servicio solo lee la configuración. Editarla desde la web, con auditoría, llega en H10.
            migrationBuilder.Sql($"GRANT SELECT ON lis_practice, lis_practice_item, test_mapping TO {DatabaseRoles.Application};");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "test_mapping");

            migrationBuilder.DropTable(
                name: "lis_practice_item");

            migrationBuilder.DropTable(
                name: "lis_practice");
        }
    }
}
