using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutritionTrackingApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FoodDiaryEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    MealType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    WeightGrams = table.Column<double>(type: "float", nullable: false),
                    Calories = table.Column<double>(type: "float", nullable: false),
                    ProteinGrams = table.Column<double>(type: "float", nullable: false),
                    FatGrams = table.Column<double>(type: "float", nullable: false),
                    CarbsGrams = table.Column<double>(type: "float", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FoodDiaryEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Products",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Calories = table.Column<double>(type: "float", nullable: false),
                    ProteinGrams = table.Column<double>(type: "float", nullable: false),
                    FatGrams = table.Column<double>(type: "float", nullable: false),
                    CarbsGrams = table.Column<double>(type: "float", nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Micronutrients_VitaminAMcg = table.Column<double>(type: "float", nullable: true),
                    Micronutrients_VitaminCMg = table.Column<double>(type: "float", nullable: true),
                    Micronutrients_VitaminDMcg = table.Column<double>(type: "float", nullable: true),
                    Micronutrients_VitaminB12Mcg = table.Column<double>(type: "float", nullable: true),
                    Micronutrients_CalciumMg = table.Column<double>(type: "float", nullable: true),
                    Micronutrients_IronMg = table.Column<double>(type: "float", nullable: true),
                    Micronutrients_PotassiumMg = table.Column<double>(type: "float", nullable: true),
                    Micronutrients_SodiumMg = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FoodDiaryEntries_Date",
                table: "FoodDiaryEntries",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_FoodDiaryEntries_Date_MealType",
                table: "FoodDiaryEntries",
                columns: new[] { "Date", "MealType" });

            migrationBuilder.CreateIndex(
                name: "IX_FoodDiaryEntries_ProductId",
                table: "FoodDiaryEntries",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_ExternalId",
                table: "Products",
                column: "ExternalId",
                unique: true,
                filter: "[ExternalId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Name",
                table: "Products",
                column: "Name");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FoodDiaryEntries");

            migrationBuilder.DropTable(
                name: "Products");
        }
    }
}
