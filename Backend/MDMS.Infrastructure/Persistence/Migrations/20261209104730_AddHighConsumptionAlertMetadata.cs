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
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    ALTER TABLE "Alerts" ADD COLUMN IF NOT EXISTS "ConsumptionKwh" numeric(12,2);
                    ALTER TABLE "Alerts" ADD COLUMN IF NOT EXISTS "PeriodEnd" date;
                    ALTER TABLE "Alerts" ADD COLUMN IF NOT EXISTS "PeriodStart" date;
                    ALTER TABLE "Alerts" ADD COLUMN IF NOT EXISTS "ThresholdKwh" numeric(12,2);
                    ALTER TABLE "Alerts"
                        ADD COLUMN IF NOT EXISTS "Type" character varying(30) NOT NULL DEFAULT 'General';
                END $$;
                """);
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_Alerts_HighConsumption_Meter_Period"
                    ON "Alerts" ("MeterId", "PeriodStart", "PeriodEnd")
                    WHERE "Type" = 'HighConsumption'
                      AND "MeterId" IS NOT NULL
                      AND "PeriodStart" IS NOT NULL
                      AND "PeriodEnd" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM "Alerts"
                        WHERE "Type" <> 'General'
                           OR "PeriodStart" IS NOT NULL
                           OR "PeriodEnd" IS NOT NULL
                           OR "ConsumptionKwh" IS NOT NULL
                           OR "ThresholdKwh" IS NOT NULL
                    ) THEN
                        RAISE EXCEPTION 'Refusing to remove high-consumption alert metadata while alert records contain values.';
                    END IF;

                    DROP INDEX IF EXISTS "IX_Alerts_HighConsumption_Meter_Period";
                    ALTER TABLE "Alerts" DROP COLUMN IF EXISTS "ConsumptionKwh";
                    ALTER TABLE "Alerts" DROP COLUMN IF EXISTS "PeriodEnd";
                    ALTER TABLE "Alerts" DROP COLUMN IF EXISTS "PeriodStart";
                    ALTER TABLE "Alerts" DROP COLUMN IF EXISTS "ThresholdKwh";
                    ALTER TABLE "Alerts" DROP COLUMN IF EXISTS "Type";
                END $$;
                """);
        }
    }
}
