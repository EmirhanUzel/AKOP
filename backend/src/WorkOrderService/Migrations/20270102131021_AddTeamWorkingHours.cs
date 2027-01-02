using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkOrderService.Migrations
{
    /// <inheritdoc />
    public partial class AddTeamWorkingHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "WorkDays",
                table: "FieldTeams",
                type: "integer",
                nullable: false,
                defaultValue: 31);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "WorkEndsAt",
                table: "FieldTeams",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(17, 0, 0));

            migrationBuilder.AddColumn<TimeOnly>(
                name: "WorkStartsAt",
                table: "FieldTeams",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(8, 0, 0));

            migrationBuilder.AddCheckConstraint(
                name: "CK_FieldTeams_WorkDays",
                table: "FieldTeams",
                sql: "\"WorkDays\" BETWEEN 1 AND 127");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FieldTeams_WorkHours",
                table: "FieldTeams",
                sql: "\"WorkStartsAt\" <> \"WorkEndsAt\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_FieldTeams_WorkDays",
                table: "FieldTeams");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FieldTeams_WorkHours",
                table: "FieldTeams");

            migrationBuilder.DropColumn(
                name: "WorkDays",
                table: "FieldTeams");

            migrationBuilder.DropColumn(
                name: "WorkEndsAt",
                table: "FieldTeams");

            migrationBuilder.DropColumn(
                name: "WorkStartsAt",
                table: "FieldTeams");
        }
    }
}
