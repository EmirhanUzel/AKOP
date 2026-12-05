using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReportService.Migrations
{
    /// <inheritdoc />
    public partial class AddDuplicateOfToReport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DuplicateOfReportId",
                table: "Reports",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reports_DuplicateOfReportId",
                table: "Reports",
                column: "DuplicateOfReportId");

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_Reports_DuplicateOfReportId",
                table: "Reports",
                column: "DuplicateOfReportId",
                principalTable: "Reports",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reports_Reports_DuplicateOfReportId",
                table: "Reports");

            migrationBuilder.DropIndex(
                name: "IX_Reports_DuplicateOfReportId",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "DuplicateOfReportId",
                table: "Reports");
        }
    }
}
