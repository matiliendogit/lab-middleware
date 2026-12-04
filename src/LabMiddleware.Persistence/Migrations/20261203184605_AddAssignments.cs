using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LabMiddleware.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "device_sample_id",
                table: "review_case",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "proposal_json",
                table: "review_case",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "protocol_determination_id",
                table: "review_case",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "raw_message_id",
                table: "review_case",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "received_result_id",
                table: "review_case",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "device_sample",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    device_id = table.Column<int>(type: "integer", nullable: false),
                    sample_number = table.Column<string>(type: "text", nullable: false),
                    sample_time_text = table.Column<string>(type: "text", nullable: false),
                    identification_text = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_device_sample", x => x.id);
                    table.ForeignKey(
                        name: "fk_device_sample_device_device_id",
                        column: x => x.device_id,
                        principalTable: "device",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "result_assignment",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    received_result_id = table.Column<long>(type: "bigint", nullable: false),
                    protocol_determination_id = table.Column<long>(type: "bigint", nullable: false),
                    origin = table.Column<string>(type: "text", nullable: false),
                    rule = table.Column<string>(type: "text", nullable: false),
                    is_current = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_result_assignment", x => x.id);
                    table.ForeignKey(
                        name: "fk_result_assignment_protocol_determination_protocol_determina",
                        column: x => x.protocol_determination_id,
                        principalTable: "protocol_determination",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_result_assignment_received_result_received_result_id",
                        column: x => x.received_result_id,
                        principalTable: "received_result",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sample_result",
                columns: table => new
                {
                    received_result_id = table.Column<long>(type: "bigint", nullable: false),
                    device_sample_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sample_result", x => x.received_result_id);
                    table.ForeignKey(
                        name: "fk_sample_result_device_sample_device_sample_id",
                        column: x => x.device_sample_id,
                        principalTable: "device_sample",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sample_result_received_result_received_result_id",
                        column: x => x.received_result_id,
                        principalTable: "received_result",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_review_case_device_sample_id",
                table: "review_case",
                column: "device_sample_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_case_protocol_determination_id",
                table: "review_case",
                column: "protocol_determination_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_case_raw_message_id",
                table: "review_case",
                column: "raw_message_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_case_received_result_id",
                table: "review_case",
                column: "received_result_id");

            migrationBuilder.CreateIndex(
                name: "ix_device_sample_device_id_sample_number_sample_time_text_iden",
                table: "device_sample",
                columns: new[] { "device_id", "sample_number", "sample_time_text", "identification_text" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_result_assignment_protocol_determination_id",
                table: "result_assignment",
                column: "protocol_determination_id");

            migrationBuilder.CreateIndex(
                name: "ix_result_assignment_received_result_id",
                table: "result_assignment",
                column: "received_result_id",
                unique: true,
                filter: "is_current");

            migrationBuilder.CreateIndex(
                name: "ix_sample_result_device_sample_id",
                table: "sample_result",
                column: "device_sample_id");

            migrationBuilder.AddForeignKey(
                name: "fk_review_case_device_sample_device_sample_id",
                table: "review_case",
                column: "device_sample_id",
                principalTable: "device_sample",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_review_case_protocol_determination_protocol_determination_id",
                table: "review_case",
                column: "protocol_determination_id",
                principalTable: "protocol_determination",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_review_case_raw_message_raw_message_id",
                table: "review_case",
                column: "raw_message_id",
                principalTable: "raw_message",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_review_case_received_result_received_result_id",
                table: "review_case",
                column: "received_result_id",
                principalTable: "received_result",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            GrantPermissions(migrationBuilder);
        }

        /// <summary>
        /// Capa de interpretación (doc 03 §1): el servicio lee, inserta y modifica, pero no borra. Solo la purga (H12) borra.
        /// </summary>
        private static void GrantPermissions(MigrationBuilder migrationBuilder)
        {
            const string InterpretationTables = "device_sample, sample_result, result_assignment";

            migrationBuilder.Sql($"GRANT SELECT, INSERT, UPDATE ON {InterpretationTables} TO {DatabaseRoles.Application};");
            migrationBuilder.Sql($"GRANT SELECT, DELETE ON {InterpretationTables} TO {DatabaseRoles.Purge};");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_review_case_device_sample_device_sample_id",
                table: "review_case");

            migrationBuilder.DropForeignKey(
                name: "fk_review_case_protocol_determination_protocol_determination_id",
                table: "review_case");

            migrationBuilder.DropForeignKey(
                name: "fk_review_case_raw_message_raw_message_id",
                table: "review_case");

            migrationBuilder.DropForeignKey(
                name: "fk_review_case_received_result_received_result_id",
                table: "review_case");

            migrationBuilder.DropTable(
                name: "result_assignment");

            migrationBuilder.DropTable(
                name: "sample_result");

            migrationBuilder.DropTable(
                name: "device_sample");

            migrationBuilder.DropIndex(
                name: "ix_review_case_device_sample_id",
                table: "review_case");

            migrationBuilder.DropIndex(
                name: "ix_review_case_protocol_determination_id",
                table: "review_case");

            migrationBuilder.DropIndex(
                name: "ix_review_case_raw_message_id",
                table: "review_case");

            migrationBuilder.DropIndex(
                name: "ix_review_case_received_result_id",
                table: "review_case");

            migrationBuilder.DropColumn(
                name: "device_sample_id",
                table: "review_case");

            migrationBuilder.DropColumn(
                name: "proposal_json",
                table: "review_case");

            migrationBuilder.DropColumn(
                name: "protocol_determination_id",
                table: "review_case");

            migrationBuilder.DropColumn(
                name: "raw_message_id",
                table: "review_case");

            migrationBuilder.DropColumn(
                name: "received_result_id",
                table: "review_case");
        }
    }
}
