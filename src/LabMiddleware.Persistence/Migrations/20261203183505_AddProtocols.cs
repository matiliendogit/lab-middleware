using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LabMiddleware.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProtocols : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "protocol",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    number = table.Column<string>(type: "text", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    time_text = table.Column<string>(type: "text", nullable: false),
                    patient_json = table.Column<string>(type: "jsonb", nullable: false),
                    free_text_lines = table.Column<string[]>(type: "text[]", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_protocol", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "protocol_determination",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    protocol_id = table.Column<long>(type: "bigint", nullable: false),
                    practice_code = table.Column<string>(type: "text", nullable: false),
                    practice_name = table.Column<string>(type: "text", nullable: false),
                    panel_item = table.Column<string>(type: "text", nullable: true),
                    item_order = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_protocol_determination", x => x.id);
                    table.ForeignKey(
                        name: "fk_protocol_determination_protocol_protocol_id",
                        column: x => x.protocol_id,
                        principalTable: "protocol",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "protocol_document",
                columns: table => new
                {
                    pdf_document_id = table.Column<long>(type: "bigint", nullable: false),
                    protocol_id = table.Column<long>(type: "bigint", nullable: false),
                    relation = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_protocol_document", x => x.pdf_document_id);
                    table.ForeignKey(
                        name: "fk_protocol_document_pdf_document_pdf_document_id",
                        column: x => x.pdf_document_id,
                        principalTable: "pdf_document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_protocol_document_protocol_protocol_id",
                        column: x => x.protocol_id,
                        principalTable: "protocol",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "review_case",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    type = table.Column<string>(type: "text", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    subject_key = table.Column<string>(type: "text", nullable: false),
                    protocol_id = table.Column<long>(type: "bigint", nullable: true),
                    pdf_document_id = table.Column<long>(type: "bigint", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    opened_by = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_review_case", x => x.id);
                    table.ForeignKey(
                        name: "fk_review_case_pdf_document_pdf_document_id",
                        column: x => x.pdf_document_id,
                        principalTable: "pdf_document",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_review_case_protocol_protocol_id",
                        column: x => x.protocol_id,
                        principalTable: "protocol",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_protocol_number",
                table: "protocol",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_protocol_determination_protocol_id_practice_code_panel_item",
                table: "protocol_determination",
                columns: new[] { "protocol_id", "practice_code", "panel_item" });

            migrationBuilder.CreateIndex(
                name: "ix_protocol_document_protocol_id",
                table: "protocol_document",
                column: "protocol_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_case_pdf_document_id",
                table: "review_case",
                column: "pdf_document_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_case_protocol_id",
                table: "review_case",
                column: "protocol_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_case_subject_key",
                table: "review_case",
                column: "subject_key",
                unique: true,
                filter: "status = 'Open'");

            GrantPermissions(migrationBuilder);
        }

        /// <summary>
        /// Capa de interpretación (doc 03 §1): el servicio lee, inserta y modifica (versiones y estados), pero no borra.
        /// Solo la purga (H12) borra.
        /// </summary>
        private static void GrantPermissions(MigrationBuilder migrationBuilder)
        {
            const string InterpretationTables = "protocol, protocol_determination, protocol_document, review_case";

            migrationBuilder.Sql($"GRANT SELECT, INSERT, UPDATE ON {InterpretationTables} TO {DatabaseRoles.Application};");
            migrationBuilder.Sql($"GRANT SELECT, DELETE ON {InterpretationTables} TO {DatabaseRoles.Purge};");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "protocol_determination");

            migrationBuilder.DropTable(
                name: "protocol_document");

            migrationBuilder.DropTable(
                name: "review_case");

            migrationBuilder.DropTable(
                name: "protocol");
        }
    }
}
