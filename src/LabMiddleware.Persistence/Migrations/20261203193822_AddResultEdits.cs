using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LabMiddleware.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddResultEdits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "closed_by",
                table: "review_case",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "operator",
                table: "review_case",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "resolution",
                table: "review_case",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "review_case",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<long>(
                name: "chosen_result_id",
                table: "protocol_determination",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "protocol_determination",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateTable(
                name: "audit_event",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    action = table.Column<string>(type: "text", nullable: false),
                    entity_type = table.Column<string>(type: "text", nullable: false),
                    entity_id = table.Column<long>(type: "bigint", nullable: false),
                    before_json = table.Column<string>(type: "jsonb", nullable: true),
                    after_json = table.Column<string>(type: "jsonb", nullable: true),
                    origin = table.Column<string>(type: "text", nullable: false),
                    @operator = table.Column<string>(name: "operator", type: "text", nullable: true),
                    workstation = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_event", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "result_value_version",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    received_result_id = table.Column<long>(type: "bigint", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    dilution_factor = table.Column<decimal>(type: "numeric", nullable: true),
                    manual_value_text = table.Column<string>(type: "text", nullable: true),
                    manual_value = table.Column<decimal>(type: "numeric", nullable: true),
                    displayed_value = table.Column<decimal>(type: "numeric", nullable: true),
                    is_doubtful = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "text", nullable: true),
                    @operator = table.Column<string>(name: "operator", type: "text", nullable: true),
                    workstation = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_result_value_version", x => x.id);
                    table.ForeignKey(
                        name: "fk_result_value_version_received_result_received_result_id",
                        column: x => x.received_result_id,
                        principalTable: "received_result",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_protocol_determination_chosen_result_id",
                table: "protocol_determination",
                column: "chosen_result_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_event_entity_type_entity_id",
                table: "audit_event",
                columns: new[] { "entity_type", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_result_value_version_received_result_id_version_number",
                table: "result_value_version",
                columns: new[] { "received_result_id", "version_number" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_protocol_determination_received_results_chosen_result_id",
                table: "protocol_determination",
                column: "chosen_result_id",
                principalTable: "received_result",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            GrantPermissions(migrationBuilder);
        }

        /// <summary>
        /// Las versiones del valor y la auditoría son de solo agregado: el servicio lee e inserta, nunca modifica ni borra
        /// (doc 03 §1 y §5). Solo la purga (H12) borra.
        /// </summary>
        private static void GrantPermissions(MigrationBuilder migrationBuilder)
        {
            const string AppendOnlyTables = "result_value_version, audit_event";
            migrationBuilder.Sql($"GRANT SELECT, INSERT ON {AppendOnlyTables} TO {DatabaseRoles.Application};");
            migrationBuilder.Sql($"GRANT SELECT, DELETE ON {AppendOnlyTables} TO {DatabaseRoles.Purge};");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_protocol_determination_received_results_chosen_result_id",
                table: "protocol_determination");

            migrationBuilder.DropTable(
                name: "audit_event");

            migrationBuilder.DropTable(
                name: "result_value_version");

            migrationBuilder.DropIndex(
                name: "ix_protocol_determination_chosen_result_id",
                table: "protocol_determination");

            migrationBuilder.DropColumn(
                name: "closed_by",
                table: "review_case");

            migrationBuilder.DropColumn(
                name: "operator",
                table: "review_case");

            migrationBuilder.DropColumn(
                name: "resolution",
                table: "review_case");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "review_case");

            migrationBuilder.DropColumn(
                name: "chosen_result_id",
                table: "protocol_determination");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "protocol_determination");
        }
    }
}
