using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LabMiddleware.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProtocolPrint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "protocol_print",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    protocol_id = table.Column<long>(type: "bigint", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    fingerprint = table.Column<string>(type: "text", nullable: false),
                    printed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    workstation = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_protocol_print", x => x.id);
                    table.ForeignKey(
                        name: "fk_protocol_print_protocol_protocol_id",
                        column: x => x.protocol_id,
                        principalTable: "protocol",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_protocol_print_protocol_id_version",
                table: "protocol_print",
                columns: new[] { "protocol_id", "version" },
                unique: true);

            GrantPermissions(migrationBuilder);
        }

        /// <summary>Las impresiones son de solo agregado (doc 07 §3.2): el servicio lee e inserta. Solo la purga (H12) borra.</summary>
        private static void GrantPermissions(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"GRANT SELECT, INSERT ON protocol_print TO {DatabaseRoles.Application};");
            migrationBuilder.Sql($"GRANT SELECT, DELETE ON protocol_print TO {DatabaseRoles.Purge};");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "protocol_print");
        }
    }
}
