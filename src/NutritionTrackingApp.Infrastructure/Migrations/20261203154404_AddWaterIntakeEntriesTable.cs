using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutritionTrackingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWaterIntakeEntriesTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WaterIntakeEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmountMl = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    ConsumedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaterIntakeEntries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WaterIntakeEntries_Date",
                table: "WaterIntakeEntries",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_WaterIntakeEntries_UserId",
                table: "WaterIntakeEntries",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_WaterIntakeEntries_UserId_Date",
                table: "WaterIntakeEntries",
                columns: new[] { "UserId", "Date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WaterIntakeEntries");
        }
    }
}
