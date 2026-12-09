-- Idempotent metadata-only backfill for legacy bills.
--
-- Source findings:
--   1. The verified historical tariff across legacy bills is 8.25 INR/kWh
--      (confirmed against Settings['billing.ratePerKwh'] = '8.25' and every
--      bill's stored Amount = ROUND(ConsumptionKwh * 8.25, 2)).
--   2. Some legacy monthly bills (Feb, Apr, Jun, Sep, Nov 2026) were seeded with
--      PeriodStart = PeriodEnd.AddMonths(-1).AddTicks(1), which shifts PeriodStart
--      1-3 days earlier into the preceding calendar month because of .NET
--      DateTimeOffset.AddMonths(-1) clamping on shorter months. For end-of-month
--      bills whose PeriodStart precedes the UTC month start of PeriodEnd, the true
--      billing period starts at date_trunc('month', PeriodEnd AT TIME ZONE 'UTC')
--      and the opening reading is the latest reading strictly before that UTC month
--      start (< MonthStart), while the closing reading is the latest reading in
--      [MonthStart, PeriodEnd].
--   3. Bills without an opening reading in MeterReadings (e.g. Dec 2025) are left
--      null rather than inventing an opening reading.
--
-- Safety guarantees:
--   - Only rows where MeterId, OpeningReading, ClosingReading, and TariffPerKwh
--     are all NULL can be updated.
--   - A bill is updated only when a unique installed meter for its customer has
--     actual readings reproducing both ConsumptionKwh and Amount at 8.25 INR/kWh
--     and does not collide with IX_Bills_MeterId_PeriodStart_PeriodEnd.
--   - Amount, ConsumptionKwh, Status, BillNumber, PeriodStart, PeriodEnd,
--     BillDays, and PaymentTransactions are untouched.

WITH bill_periods AS (
    SELECT
        b."Id" AS "BillId",
        b."CustomerId",
        b."PeriodStart",
        b."PeriodEnd",
        b."ConsumptionKwh",
        b."Amount",
        (date_trunc('month', b."PeriodEnd" AT TIME ZONE 'UTC') AT TIME ZONE 'UTC') AS "MonthStart",
        ((date_trunc('month', b."PeriodEnd" AT TIME ZONE 'UTC') + interval '1 month') AT TIME ZONE 'UTC') AS "NextMonthStart"
    FROM "Bills" AS b
    WHERE b."MeterId" IS NULL
      AND b."OpeningReading" IS NULL
      AND b."ClosingReading" IS NULL
      AND b."TariffPerKwh" IS NULL
),
effective_periods AS (
    SELECT
        bp.*,
        (
            bp."PeriodStart" < bp."MonthStart"
            AND bp."PeriodEnd" >= (bp."NextMonthStart" - interval '1 second')
            AND bp."PeriodEnd" < bp."NextMonthStart"
        ) AS "UseMonthBoundary",
        CASE
            WHEN bp."PeriodStart" < bp."MonthStart"
             AND bp."PeriodEnd" >= (bp."NextMonthStart" - interval '1 second')
             AND bp."PeriodEnd" < bp."NextMonthStart"
            THEN bp."MonthStart"
            ELSE bp."PeriodStart"
        END AS "EffectiveStart"
    FROM bill_periods AS bp
),
matching_meters AS (
    SELECT
        ep."BillId",
        m."Id" AS "MeterId",
        opening."CumulativeKwh" AS "OpeningReading",
        closing."CumulativeKwh" AS "ClosingReading",
        8.25::numeric(12,4) AS "TariffPerKwh",
        COUNT(*) OVER (PARTITION BY ep."BillId") AS "MatchCount"
    FROM effective_periods AS ep
    INNER JOIN "Meters" AS m
        ON m."CustomerId" = ep."CustomerId"
       AND m."InstalledAt" <= ep."EffectiveStart"
    CROSS JOIN LATERAL (
        SELECT r."CumulativeKwh"
        FROM "MeterReadings" AS r
        WHERE r."MeterId" = m."Id"
          AND (
              (ep."UseMonthBoundary" AND r."ReadAt" < ep."EffectiveStart")
              OR (NOT ep."UseMonthBoundary" AND r."ReadAt" <= ep."EffectiveStart")
          )
        ORDER BY r."ReadAt" DESC
        LIMIT 1
    ) AS opening
    CROSS JOIN LATERAL (
        SELECT r."CumulativeKwh"
        FROM "MeterReadings" AS r
        WHERE r."MeterId" = m."Id"
          AND (
              (ep."UseMonthBoundary" AND r."ReadAt" >= ep."EffectiveStart" AND r."ReadAt" <= ep."PeriodEnd")
              OR (NOT ep."UseMonthBoundary" AND r."ReadAt" > ep."EffectiveStart" AND r."ReadAt" <= ep."PeriodEnd")
          )
        ORDER BY r."ReadAt" DESC
        LIMIT 1
    ) AS closing
    WHERE closing."CumulativeKwh" >= opening."CumulativeKwh"
      AND ROUND(closing."CumulativeKwh" - opening."CumulativeKwh", 2) = ep."ConsumptionKwh"
      AND ROUND(ROUND(closing."CumulativeKwh" - opening."CumulativeKwh", 2) * 8.25, 2) = ep."Amount"
      AND NOT EXISTS (
          SELECT 1
          FROM "Bills" AS existing
          WHERE existing."MeterId" = m."Id"
            AND existing."PeriodStart" = ep."PeriodStart"
            AND existing."PeriodEnd" = ep."PeriodEnd"
      )
),
verified AS (
    SELECT "BillId", "MeterId", "OpeningReading", "ClosingReading", "TariffPerKwh"
    FROM matching_meters
    WHERE "MatchCount" = 1
)
UPDATE "Bills" AS b
SET "MeterId" = verified."MeterId",
    "OpeningReading" = verified."OpeningReading",
    "ClosingReading" = verified."ClosingReading",
    "TariffPerKwh" = verified."TariffPerKwh"
FROM verified
WHERE b."Id" = verified."BillId"
  AND b."MeterId" IS NULL
  AND b."OpeningReading" IS NULL
  AND b."ClosingReading" IS NULL
  AND b."TariffPerKwh" IS NULL
RETURNING b."Id", b."CustomerId", b."MeterId", b."OpeningReading", b."ClosingReading", b."TariffPerKwh";
