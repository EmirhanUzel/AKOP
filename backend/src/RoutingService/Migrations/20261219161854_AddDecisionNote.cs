using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoutingService.Migrations
{
    /// <inheritdoc />
    public partial class AddDecisionNote : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "RoutingDecisions",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Note",
                table: "RoutingDecisions");
        }
    }
}
