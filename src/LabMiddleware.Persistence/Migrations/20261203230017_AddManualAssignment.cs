using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabMiddleware.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddManualAssignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "number_set_at",
                table: "protocol",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "origin",
                table: "protocol",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "original_number",
                table: "protocol",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "protocol",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            // Los protocolos que ya existen vinieron todos de un PDF y conservan su número desde que se crearon.
            migrationBuilder.Sql("UPDATE protocol SET original_number = number, number_set_at = created_at, origin = 'Pdf';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "number_set_at",
                table: "protocol");

            migrationBuilder.DropColumn(
                name: "origin",
                table: "protocol");

            migrationBuilder.DropColumn(
                name: "original_number",
                table: "protocol");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "protocol");
        }
    }
}
