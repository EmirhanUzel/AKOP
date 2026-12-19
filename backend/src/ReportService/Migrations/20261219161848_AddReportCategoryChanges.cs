using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReportService.Migrations
{
    /// <inheritdoc />
    public partial class AddReportCategoryChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReportCategoryChanges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportId = table.Column<Guid>(type: "uuid", nullable: false),
                    FromCategoryCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    FromSubcategoryCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ToCategoryCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ToSubcategoryCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ByUserId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ByOrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportCategoryChanges", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReportCategoryChanges_ReportId",
                table: "ReportCategoryChanges",
                column: "ReportId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReportCategoryChanges");
        }
    }
}
