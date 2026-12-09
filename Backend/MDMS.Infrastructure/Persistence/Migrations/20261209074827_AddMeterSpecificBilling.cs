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
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    ALTER TABLE "Bills" ADD COLUMN IF NOT EXISTS "ClosingReading" numeric(14,2);
                    ALTER TABLE "Bills" ADD COLUMN IF NOT EXISTS "MeterId" integer;
                    ALTER TABLE "Bills" ADD COLUMN IF NOT EXISTS "OpeningReading" numeric(14,2);
                    ALTER TABLE "Bills" ADD COLUMN IF NOT EXISTS "TariffPerKwh" numeric(12,4);

                    IF NOT EXISTS (
                        SELECT 1 FROM pg_constraint
                        WHERE conname = 'FK_Bills_Meters_MeterId'
                          AND conrelid = '"Bills"'::regclass
                    ) THEN
                        ALTER TABLE "Bills"
                            ADD CONSTRAINT "FK_Bills_Meters_MeterId"
                            FOREIGN KEY ("MeterId") REFERENCES "Meters" ("Id") ON DELETE RESTRICT;
                    END IF;
                END $$;
                """);
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_Bills_MeterId_PeriodStart_PeriodEnd"
                    ON "Bills" ("MeterId", "PeriodStart", "PeriodEnd");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM "Bills"
                        WHERE "MeterId" IS NOT NULL
                           OR "OpeningReading" IS NOT NULL
                           OR "ClosingReading" IS NOT NULL
                           OR "TariffPerKwh" IS NOT NULL
                    ) THEN
                        RAISE EXCEPTION 'Refusing to remove meter billing data while bills contain meter or reading details.';
                    END IF;

                    ALTER TABLE "Bills" DROP CONSTRAINT IF EXISTS "FK_Bills_Meters_MeterId";
                    DROP INDEX IF EXISTS "IX_Bills_MeterId_PeriodStart_PeriodEnd";
                    ALTER TABLE "Bills" DROP COLUMN IF EXISTS "ClosingReading";
                    ALTER TABLE "Bills" DROP COLUMN IF EXISTS "MeterId";
                    ALTER TABLE "Bills" DROP COLUMN IF EXISTS "OpeningReading";
                    ALTER TABLE "Bills" DROP COLUMN IF EXISTS "TariffPerKwh";
                END $$;
                """);
        }
    }
}
