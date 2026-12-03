using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LabMiddleware.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPdfDocument : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pdf_document",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    file_name = table.Column<string>(type: "text", nullable: false),
                    original_path = table.Column<string>(type: "text", nullable: false),
                    sha256 = table.Column<byte[]>(type: "bytea", nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    detected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    copy_path = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    rejection_reasons = table.Column<string[]>(type: "text[]", nullable: false),
                    rejection_detail = table.Column<string>(type: "text", nullable: true),
                    warnings = table.Column<string[]>(type: "text[]", nullable: false),
                    protocol_number = table.Column<string>(type: "text", nullable: true),
                    order_json = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pdf_document", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_pdf_document_protocol_number",
                table: "pdf_document",
                column: "protocol_number");

            migrationBuilder.CreateIndex(
                name: "ix_pdf_document_sha256",
                table: "pdf_document",
                column: "sha256",
                unique: true);

            // Capa inmutable (doc 03 §1): el servicio lee e inserta; solo la purga (H12) borra.
            migrationBuilder.Sql($"GRANT SELECT, INSERT ON pdf_document TO {DatabaseRoles.Application};");
            migrationBuilder.Sql($"GRANT SELECT, DELETE ON pdf_document TO {DatabaseRoles.Purge};");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pdf_document");
        }
    }
}
