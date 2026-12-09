using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MDMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMeterSpecificBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ClosingReading",
                table: "Bills",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MeterId",
                table: "Bills",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OpeningReading",
                table: "Bills",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TariffPerKwh",
                table: "Bills",
                type: "numeric(12,4)",
                precision: 12,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bills_MeterId_PeriodStart_PeriodEnd",
                table: "Bills",
                columns: new[] { "MeterId", "PeriodStart", "PeriodEnd" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Bills_Meters_MeterId",
                table: "Bills",
                column: "MeterId",
                principalTable: "Meters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Bills_Meters_MeterId",
                table: "Bills");

            migrationBuilder.DropIndex(
                name: "IX_Bills_MeterId_PeriodStart_PeriodEnd",
                table: "Bills");

            migrationBuilder.DropColumn("ClosingReading", "Bills");
            migrationBuilder.DropColumn("MeterId", "Bills");
            migrationBuilder.DropColumn("OpeningReading", "Bills");
            migrationBuilder.DropColumn("TariffPerKwh", "Bills");
        }
    }
}
