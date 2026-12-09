using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MDMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHighConsumptionAlertMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ConsumptionKwh",
                table: "Alerts",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PeriodEnd",
                table: "Alerts",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PeriodStart",
                table: "Alerts",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ThresholdKwh",
                table: "Alerts",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "Alerts",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "General");

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_HighConsumption_Meter_Period",
                table: "Alerts",
                columns: new[] { "MeterId", "PeriodStart", "PeriodEnd" },
                unique: true,
                filter: "\"Type\" = 'HighConsumption' AND \"MeterId\" IS NOT NULL AND \"PeriodStart\" IS NOT NULL AND \"PeriodEnd\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Alerts_HighConsumption_Meter_Period",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "ConsumptionKwh",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "PeriodEnd",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "PeriodStart",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "ThresholdKwh",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Alerts");
        }
    }
}
