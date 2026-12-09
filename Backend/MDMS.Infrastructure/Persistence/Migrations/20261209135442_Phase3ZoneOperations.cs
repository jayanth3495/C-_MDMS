﻿using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MDMS.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Phase 3 zone operations, reconciled with the local Phase 3 migrations.
    /// Bills.MeterId, PaymentTransactions, Alerts.ConsumptionKwh/ThresholdKwh and IX_Alerts_MeterId
    /// are provided by AddMeterSpecificBilling, AddPhase3PaymentTransactions and
    /// AddHighConsumptionAlertMetadata, so this migration only adds the zone-evaluation alert
    /// columns and the bulk meter command tables.
    /// </summary>
    public partial class Phase3ZoneOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ZoneId",
                table: "Alerts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EvaluationStart",
                table: "Alerts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EvaluationEnd",
                table: "Alerts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BulkCommandRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ZoneId = table.Column<int>(type: "integer", nullable: false),
                    RequestedByUserId = table.Column<int>(type: "integer", nullable: false),
                    CommandType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BulkCommandRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BulkCommandRequests_AspNetUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BulkCommandRequests_Zones_ZoneId",
                        column: x => x.ZoneId,
                        principalTable: "Zones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BulkMeterCommands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    MeterId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Result = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BulkMeterCommands", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BulkMeterCommands_BulkCommandRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "BulkCommandRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BulkMeterCommands_Meters_MeterId",
                        column: x => x.MeterId,
                        principalTable: "Meters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_MeterId_EvaluationStart_EvaluationEnd",
                table: "Alerts",
                columns: new[] { "MeterId", "EvaluationStart", "EvaluationEnd" },
                unique: true,
                filter: "\"MeterId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Alerts_ZoneId",
                table: "Alerts",
                column: "ZoneId");

            migrationBuilder.CreateIndex(
                name: "IX_BulkCommandRequests_RequestedByUserId",
                table: "BulkCommandRequests",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BulkCommandRequests_ZoneId_RequestedAt",
                table: "BulkCommandRequests",
                columns: new[] { "ZoneId", "RequestedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BulkMeterCommands_MeterId",
                table: "BulkMeterCommands",
                column: "MeterId");

            migrationBuilder.CreateIndex(
                name: "IX_BulkMeterCommands_RequestId_MeterId",
                table: "BulkMeterCommands",
                columns: new[] { "RequestId", "MeterId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Alerts_Zones_ZoneId",
                table: "Alerts",
                column: "ZoneId",
                principalTable: "Zones",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Alerts_Zones_ZoneId",
                table: "Alerts");

            migrationBuilder.DropTable(
                name: "BulkMeterCommands");

            migrationBuilder.DropTable(
                name: "BulkCommandRequests");

            migrationBuilder.DropIndex(
                name: "IX_Alerts_MeterId_EvaluationStart_EvaluationEnd",
                table: "Alerts");

            migrationBuilder.DropIndex(
                name: "IX_Alerts_ZoneId",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "EvaluationEnd",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "EvaluationStart",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "ZoneId",
                table: "Alerts");
        }
    }
}
