using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NeivoFlow.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Destinations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Target",
                table: "Services",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "TimeoutMs",
                table: "Services",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string[]>(
                name: "Types",
                table: "Services",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: "Billing",
                columns: new[] { "Target", "TimeoutMs", "Types" },
                values: new object[] { "Billing", 6000, new[] { "order.created", "order.cancelled", "invoice.requested" } });

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: "Inventory",
                columns: new[] { "Target", "TimeoutMs", "Types" },
                values: new object[] { "Inventory", 6000, new[] { "order.created", "order.cancelled", "inventory.updated" } });

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: "Logistics",
                columns: new[] { "Target", "TimeoutMs", "Types" },
                values: new object[] { "Logistics", 6000, new[] { "order.created", "shipment.requested" } });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Target",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "TimeoutMs",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "Types",
                table: "Services");
        }
    }
}
