using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NeivoFlow.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SimulationOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EventType",
                table: "Runs",
                type: "text",
                nullable: false,
                defaultValue: "order.created");

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                table: "Runs",
                type: "text",
                nullable: false,
                defaultValue: "mixed");

            migrationBuilder.AddColumn<int>(
                name: "Rate",
                table: "Runs",
                type: "integer",
                nullable: false,
                defaultValue: 12);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EventType",
                table: "Runs");

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "Runs");

            migrationBuilder.DropColumn(
                name: "Rate",
                table: "Runs");
        }
    }
}
