using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NeivoFlow.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GuestVisits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "VisitId",
                table: "Runs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VisitId",
                table: "Logs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Visits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Network = table.Column<string>(type: "text", nullable: false),
                    Expires = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NextAdmission = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Revoked = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Visits", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Runs_VisitId",
                table: "Runs",
                column: "VisitId");

            migrationBuilder.CreateIndex(
                name: "IX_Visits_Network",
                table: "Visits",
                column: "Network",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Visits");

            migrationBuilder.DropIndex(
                name: "IX_Runs_VisitId",
                table: "Runs");

            migrationBuilder.DropColumn(
                name: "VisitId",
                table: "Runs");

            migrationBuilder.DropColumn(
                name: "VisitId",
                table: "Logs");
        }
    }
}
