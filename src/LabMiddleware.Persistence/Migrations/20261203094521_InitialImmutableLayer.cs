using System;
using System.Net;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LabMiddleware.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialImmutableLayer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "device",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    adapter = table.Column<string>(type: "text", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_device", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "device_connection",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_id = table.Column<int>(type: "integer", nullable: false),
                    remote_address = table.Column<IPAddress>(type: "inet", nullable: false),
                    remote_port = table.Column<int>(type: "integer", nullable: false),
                    opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    close_reason = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_device_connection", x => x.id);
                    table.ForeignKey(
                        name: "fk_device_connection_device_device_id",
                        column: x => x.device_id,
                        principalTable: "device",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "raw_message",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    device_id = table.Column<int>(type: "integer", nullable: false),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    journal_file = table.Column<string>(type: "text", nullable: false),
                    journal_offset = table.Column<long>(type: "bigint", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    record_kind = table.Column<string>(type: "text", nullable: false),
                    bytes = table.Column<byte[]>(type: "bytea", nullable: false),
                    sha256 = table.Column<byte[]>(type: "bytea", nullable: false),
                    ack_bytes = table.Column<byte[]>(type: "bytea", nullable: true),
                    message_type = table.Column<string>(type: "text", nullable: true),
                    message_control_id = table.Column<string>(type: "text", nullable: true),
                    device_time_text = table.Column<string>(type: "text", nullable: true),
                    result_type = table.Column<string>(type: "text", nullable: true),
                    parse_status = table.Column<string>(type: "text", nullable: false),
                    parse_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_raw_message", x => x.id);
                    table.ForeignKey(
                        name: "fk_raw_message_device_connection_connection_id",
                        column: x => x.connection_id,
                        principalTable: "device_connection",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_raw_message_device_device_id",
                        column: x => x.device_id,
                        principalTable: "device",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "received_quality_control",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    raw_message_id = table.Column<long>(type: "bigint", nullable: false),
                    device_id = table.Column<int>(type: "integer", nullable: false),
                    test_code = table.Column<string>(type: "text", nullable: false),
                    test_name = table.Column<string>(type: "text", nullable: false),
                    control_time_text = table.Column<string>(type: "text", nullable: false),
                    control_name = table.Column<string>(type: "text", nullable: false),
                    lot = table.Column<string>(type: "text", nullable: false),
                    expiration_text = table.Column<string>(type: "text", nullable: false),
                    level = table.Column<string>(type: "text", nullable: false),
                    mean_text = table.Column<string>(type: "text", nullable: false),
                    mean = table.Column<decimal>(type: "numeric", nullable: true),
                    standard_deviation_text = table.Column<string>(type: "text", nullable: false),
                    standard_deviation = table.Column<decimal>(type: "numeric", nullable: true),
                    result_text = table.Column<string>(type: "text", nullable: false),
                    result = table.Column<decimal>(type: "numeric", nullable: true),
                    unit = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_received_quality_control", x => x.id);
                    table.ForeignKey(
                        name: "fk_received_quality_control_device_device_id",
                        column: x => x.device_id,
                        principalTable: "device",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_received_quality_control_raw_message_raw_message_id",
                        column: x => x.raw_message_id,
                        principalTable: "raw_message",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "received_result",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    raw_message_id = table.Column<long>(type: "bigint", nullable: false),
                    device_id = table.Column<int>(type: "integer", nullable: false),
                    sample_identification_text = table.Column<string>(type: "text", nullable: false),
                    protocol_number = table.Column<string>(type: "text", nullable: true),
                    protocol_candidates = table.Column<string[]>(type: "text[]", nullable: false),
                    dilution_text = table.Column<string>(type: "text", nullable: true),
                    proposed_dilution_factor = table.Column<int>(type: "integer", nullable: true),
                    extra_text = table.Column<string>(type: "text", nullable: false),
                    sample_identification_issues = table.Column<string[]>(type: "text[]", nullable: false),
                    barcode_text = table.Column<string>(type: "text", nullable: false),
                    sample_number = table.Column<string>(type: "text", nullable: false),
                    is_urgent = table.Column<bool>(type: "boolean", nullable: false),
                    sample_time_text = table.Column<string>(type: "text", nullable: false),
                    sample_type = table.Column<string>(type: "text", nullable: false),
                    value_type = table.Column<string>(type: "text", nullable: false),
                    test_code = table.Column<string>(type: "text", nullable: false),
                    test_name = table.Column<string>(type: "text", nullable: false),
                    value_text = table.Column<string>(type: "text", nullable: false),
                    value_decimal = table.Column<decimal>(type: "numeric", nullable: true),
                    unit = table.Column<string>(type: "text", nullable: false),
                    reference_range = table.Column<string>(type: "text", nullable: false),
                    flag = table.Column<string>(type: "text", nullable: false),
                    result_status = table.Column<string>(type: "text", nullable: false),
                    original_result_text = table.Column<string>(type: "text", nullable: false),
                    result_time_text = table.Column<string>(type: "text", nullable: false),
                    automatic_dilution = table.Column<string>(type: "text", nullable: false),
                    clock_offset_seconds = table.Column<decimal>(type: "numeric", nullable: true),
                    parse_issues = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_received_result", x => x.id);
                    table.ForeignKey(
                        name: "fk_received_result_device_device_id",
                        column: x => x.device_id,
                        principalTable: "device",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_received_result_raw_message_raw_message_id",
                        column: x => x.raw_message_id,
                        principalTable: "raw_message",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "device",
                columns: new[] { "id", "active", "adapter", "name" },
                values: new object[] { 1, true, "Bs200e", "BS-200E" });

            migrationBuilder.CreateIndex(
                name: "ix_device_name",
                table: "device",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_device_connection_device_id",
                table: "device_connection",
                column: "device_id");

            migrationBuilder.CreateIndex(
                name: "ix_raw_message_connection_id",
                table: "raw_message",
                column: "connection_id");

            migrationBuilder.CreateIndex(
                name: "ix_raw_message_device_id_journal_file_journal_offset",
                table: "raw_message",
                columns: new[] { "device_id", "journal_file", "journal_offset" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_received_quality_control_device_id",
                table: "received_quality_control",
                column: "device_id");

            migrationBuilder.CreateIndex(
                name: "ix_received_quality_control_raw_message_id",
                table: "received_quality_control",
                column: "raw_message_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_received_result_device_id",
                table: "received_result",
                column: "device_id");

            migrationBuilder.CreateIndex(
                name: "ix_received_result_raw_message_id",
                table: "received_result",
                column: "raw_message_id");

            GrantPermissions(migrationBuilder);
        }

        /// <summary>
        /// Doc 03 §1: lo recibido es inmutable también para la base. El servicio puede leer e insertar, pero no
        /// editar ni borrar; la única excepción es cerrar una conexión. Solo la purga (H12) puede borrar.
        /// </summary>
        private static void GrantPermissions(MigrationBuilder migrationBuilder)
        {
            const string ImmutableTables = "device_connection, raw_message, received_result, received_quality_control";

            migrationBuilder.Sql($"GRANT SELECT ON device TO {DatabaseRoles.Application};");
            migrationBuilder.Sql($"GRANT SELECT, INSERT ON {ImmutableTables} TO {DatabaseRoles.Application};");
            migrationBuilder.Sql($"GRANT UPDATE (closed_at, close_reason) ON device_connection TO {DatabaseRoles.Application};");
            migrationBuilder.Sql($"GRANT SELECT, DELETE ON {ImmutableTables} TO {DatabaseRoles.Purge};");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "received_quality_control");

            migrationBuilder.DropTable(
                name: "received_result");

            migrationBuilder.DropTable(
                name: "raw_message");

            migrationBuilder.DropTable(
                name: "device_connection");

            migrationBuilder.DropTable(
                name: "device");
        }
    }
}
