using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Products",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Sku = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Unit = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Batches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProductId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Amount = table.Column<int>(type: "INTEGER", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Batches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Batches_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Products",
                columns: new[] { "Id", "Name", "Quantity", "Sku", "Unit" },
                values: new object[,]
                {
                    { "P-001", "Молоко пастеризоване 2.5% 900г", 150, "SKU-101", "пак" },
                    { "P-002", "Хліб пшеничний нарізний", 80, "SKU-102", "шт" },
                    { "P-003", "Сир твердий Гауда 45%", 45, "SKU-103", "кг" },
                    { "P-004", "Масло вершкове 82.5% 200г", 120, "SKU-104", "пач" },
                    { "P-005", "Яблука Голден свіжі", 350, "SKU-105", "кг" },
                    { "P-006", "Борошно пшеничне вищого ґатунку 2кг", 200, "SKU-106", "пак" },
                    { "P-007", "Цукор білий кристалічний 1кг", 300, "SKU-107", "пак" },
                    { "P-008", "Кава зернова Арабіка 1кг", 6, "SKU-108", "пач" },
                    { "P-009", "Чай чорний байховий 100г", 95, "SKU-109", "уп" },
                    { "P-010", "Вода мінеральна газована 1.5л", 240, "SKU-110", "пляш" },
                    { "P-011", "Крупа гречана ядриця 1кг", 130, "SKU-111", "пак" },
                    { "P-012", "Шоколад чорний 85% 90г", 8, "SKU-112", "шт" },
                    { "P-013", "Банани свіжі фасовані", 75, "SKU-113", "кг" },
                    { "P-014", "Олія соняшникова рафінована 1л", 25, "SKU-114", "пляш" },
                    { "P-015", "Рис довгозернистий 1кг", 30, "SKU-115", "пак" },
                    { "P-016", "Йогурт полуничний 2.5%", 0, "SKU-116", "шт" },
                    { "P-017", "Кефір 2.5% 900г", 70, "SKU-117", "пак" },
                    { "P-018", "Макарони спагеті 500г", 110, "SKU-118", "пак" },
                    { "P-019", "Сік апельсиновий 1л", 150, "SKU-119", "пляш" },
                    { "P-020", "Цибуля ріпчаста", 60, "SKU-120", "кг" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Batches_ProductId",
                table: "Batches",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Sku",
                table: "Products",
                column: "Sku",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Batches");

            migrationBuilder.DropTable(
                name: "Products");
        }
    }
}
