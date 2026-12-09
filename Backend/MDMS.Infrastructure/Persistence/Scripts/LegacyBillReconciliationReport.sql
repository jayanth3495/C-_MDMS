-- Read-only reconciliation report for legacy bills (Bills with BillNumber matching 'BILL-%-%'
-- or all bills prior to generated Phase 3 bills).
-- Classifies every legacy bill into:
--   - Recovered / Populated
--   - Missing Opening Reading
--   - Reading Mismatch
--   - No Reliable Meter Association
--   - Unavailable Historical Tariff Information

WITH legacy_bills AS (
    SELECT
        b.*,
        (date_trunc('month', b."PeriodEnd" AT TIME ZONE 'UTC') AT TIME ZONE 'UTC') AS "MonthStart",
        ((date_trunc('month', b."PeriodEnd" AT TIME ZONE 'UTC') + interval '1 month') AT TIME ZONE 'UTC') AS "NextMonthStart"
    FROM "Bills" AS b
    WHERE b."BillNumber" ~ '^BILL-[0-9]{4}-[0-9]{2}$'
),
effective_bills AS (
    SELECT
        lb.*,
        (
            lb."PeriodStart" < lb."MonthStart"
            AND lb."PeriodEnd" >= (lb."NextMonthStart" - interval '1 second')
            AND lb."PeriodEnd" < lb."NextMonthStart"
        ) AS "UseMonthBoundary",
        CASE
            WHEN lb."PeriodStart" < lb."MonthStart"
             AND lb."PeriodEnd" >= (lb."NextMonthStart" - interval '1 second')
             AND lb."PeriodEnd" < lb."NextMonthStart"
            THEN lb."MonthStart"
            ELSE lb."PeriodStart"
        END AS "EffectiveStart"
    FROM legacy_bills AS lb
),
evaluated AS (
    SELECT
        eb."Id",
        eb."BillNumber",
        eb."CustomerId",
        eb."PeriodStart",
        eb."PeriodEnd",
        eb."ConsumptionKwh",
        eb."Amount",
        eb."MeterId",
        eb."OpeningReading",
        eb."ClosingReading",
        eb."TariffPerKwh",
        (
            SELECT COUNT(*)
            FROM "Meters" AS m
            WHERE m."CustomerId" = eb."CustomerId"
              AND m."InstalledAt" <= eb."EffectiveStart"
        ) AS "EligibleMeterCount",
        (
            SELECT COUNT(*)
            FROM "Meters" AS m
            CROSS JOIN LATERAL (
                SELECT r."CumulativeKwh"
                FROM "MeterReadings" AS r
                WHERE r."MeterId" = m."Id"
                  AND (
                      (eb."UseMonthBoundary" AND r."ReadAt" < eb."EffectiveStart")
                      OR (NOT eb."UseMonthBoundary" AND r."ReadAt" <= eb."EffectiveStart")
                  )
                ORDER BY r."ReadAt" DESC
                LIMIT 1
            ) AS opening
            WHERE m."CustomerId" = eb."CustomerId"
              AND m."InstalledAt" <= eb."EffectiveStart"
        ) AS "MetersWithOpeningCount",
        (
            SELECT COUNT(*)
            FROM "Meters" AS m
            CROSS JOIN LATERAL (
                SELECT r."CumulativeKwh"
                FROM "MeterReadings" AS r
                WHERE r."MeterId" = m."Id"
                  AND (
                      (eb."UseMonthBoundary" AND r."ReadAt" >= eb."EffectiveStart" AND r."ReadAt" <= eb."PeriodEnd")
                      OR (NOT eb."UseMonthBoundary" AND r."ReadAt" > eb."EffectiveStart" AND r."ReadAt" <= eb."PeriodEnd")
                  )
                ORDER BY r."ReadAt" DESC
                LIMIT 1
            ) AS closing
            WHERE m."CustomerId" = eb."CustomerId"
              AND m."InstalledAt" <= eb."EffectiveStart"
        ) AS "MetersWithClosingCount",
        (
            SELECT COUNT(*)
            FROM "Meters" AS m
            CROSS JOIN LATERAL (
                SELECT r."CumulativeKwh"
                FROM "MeterReadings" AS r
                WHERE r."MeterId" = m."Id"
                  AND (
                      (eb."UseMonthBoundary" AND r."ReadAt" < eb."EffectiveStart")
                      OR (NOT eb."UseMonthBoundary" AND r."ReadAt" <= eb."EffectiveStart")
                  )
                ORDER BY r."ReadAt" DESC
                LIMIT 1
            ) AS opening
            CROSS JOIN LATERAL (
                SELECT r."CumulativeKwh"
                FROM "MeterReadings" AS r
                WHERE r."MeterId" = m."Id"
                  AND (
                      (eb."UseMonthBoundary" AND r."ReadAt" >= eb."EffectiveStart" AND r."ReadAt" <= eb."PeriodEnd")
                      OR (NOT eb."UseMonthBoundary" AND r."ReadAt" > eb."EffectiveStart" AND r."ReadAt" <= eb."PeriodEnd")
                  )
                ORDER BY r."ReadAt" DESC
                LIMIT 1
            ) AS closing
            WHERE m."CustomerId" = eb."CustomerId"
              AND m."InstalledAt" <= eb."EffectiveStart"
              AND closing."CumulativeKwh" >= opening."CumulativeKwh"
              AND ROUND(closing."CumulativeKwh" - opening."CumulativeKwh", 2) = eb."ConsumptionKwh"
        ) AS "ConsumptionMatchCount",
        (eb."ConsumptionKwh" > 0 AND ROUND(eb."ConsumptionKwh" * 8.25, 2) = eb."Amount") AS "Tariff825Matches"
    FROM effective_bills AS eb
),
classified AS (
    SELECT
        e.*,
        CASE
            WHEN e."MeterId" IS NOT NULL
             AND e."OpeningReading" IS NOT NULL
             AND e."ClosingReading" IS NOT NULL
             AND e."TariffPerKwh" IS NOT NULL
            THEN 'Recovered'
            WHEN e."EligibleMeterCount" = 0
            THEN 'NoReliableMeterAssociation'
            WHEN e."MetersWithOpeningCount" = 0
            THEN 'MissingOpeningReading'
            WHEN e."MetersWithClosingCount" = 0 OR e."ConsumptionMatchCount" = 0
            THEN 'ReadingMismatch'
            WHEN e."ConsumptionMatchCount" > 1
            THEN 'NoReliableMeterAssociation'
            WHEN NOT e."Tariff825Matches"
            THEN 'UnavailableHistoricalTariff'
            ELSE 'UnrecoverableOther'
        END AS "Outcome",
        CASE
            WHEN e."MeterId" IS NOT NULL
             AND e."OpeningReading" IS NOT NULL
             AND e."ClosingReading" IS NOT NULL
             AND e."TariffPerKwh" IS NOT NULL
            THEN 'Verified meter, opening/closing readings, consumption, and tariff populated.'
            WHEN e."EligibleMeterCount" = 0
            THEN 'No customer meter installed on or before the effective billing period start.'
            WHEN e."MetersWithOpeningCount" = 0
            THEN 'No opening MeterReading exists at or before the effective period start; earliest reading falls after PeriodStart.'
            WHEN e."MetersWithClosingCount" = 0
            THEN 'No closing MeterReading exists within the billing period.'
            WHEN e."ConsumptionMatchCount" = 0
            THEN 'Available opening and closing readings do not match stored ConsumptionKwh.'
            WHEN e."ConsumptionMatchCount" > 1
            THEN 'Multiple candidate meters match the stored consumption for this customer and period.'
            WHEN NOT e."Tariff825Matches"
            THEN 'Stored Amount does not match verified historical tariff of 8.25 INR/kWh.'
            ELSE 'Could not uniquely verify all billing metadata fields.'
        END AS "Reason"
    FROM evaluated AS e
)
SELECT
    COUNT(*) AS "TotalLegacyBillsInspected",
    COUNT(*) FILTER (WHERE "Outcome" = 'Recovered') AS "SuccessfullyRecoveredOrPopulated",
    COUNT(*) FILTER (WHERE "Outcome" = 'MissingOpeningReading') AS "MissingOpeningReadings",
    COUNT(*) FILTER (WHERE "Outcome" = 'ReadingMismatch') AS "ReadingMismatches",
    COUNT(*) FILTER (WHERE "Outcome" = 'NoReliableMeterAssociation') AS "WithoutReliableMeterAssociation",
    COUNT(*) FILTER (WHERE "Outcome" = 'UnavailableHistoricalTariff') AS "UnavailableHistoricalTariff"
FROM classified;
