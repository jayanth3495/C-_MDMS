using MDMS.Domain;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    private static readonly DateTimeOffset SeedDate = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly string[] ZoneNames = ["North", "South", "East", "West"];
    private static readonly string[] Regions = ["North District", "South District", "East District", "West District"];
    private static readonly string[] FirstNames = ["Aarav", "Aditi", "Arjun", "Diya", "Ishaan", "Kavya", "Neel", "Riya", "Reyansh", "Saanvi", "Vihaan", "Zoya"];

    public static async Task SeedAsync(ApplicationDbContext db, CancellationToken ct = default)
    {
        if (await db.Zones.AnyAsync(ct))
        {
            if (!await db.Alerts.AnyAsync(x => x.Title == "Maintenance reminder", ct))
            {
                var meter = await db.Meters.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
                db.Alerts.Add(new Alert
                {
                    Meter = meter,
                    Title = "Maintenance reminder",
                    Description = "Scheduled preventive maintenance is due for this meter.",
                    Severity = AlertSeverity.Low,
                    Status = AlertStatus.Open,
                    CreatedAt = SeedDate.AddDays(-1)
                });
                await db.SaveChangesAsync(ct);
            }
            return;
        }

        var zones = new List<Zone>();
        var customers = new List<Customer>();
        var meters = new List<Meter>();
        var bills = new List<Bill>();
        var readings = new List<MeterReading>();
        var alerts = new List<Alert>();
        var notifications = new List<Notification>();
        var admins = new List<ZoneAdmin>();
        var preferences = new List<CustomerPreference>();
        var billDays = new List<BillDay>();

        for (var z = 0; z < ZoneNames.Length; z++)
        {
            var zone = new Zone { Name = $"{ZoneNames[z]} Zone", Code = $"ZN-{z + 1:00}", Region = Regions[z] };
            zones.Add(zone);
            admins.Add(new ZoneAdmin
            {
                Zone = zone, FullName = $"{ZoneNames[z]} Zone Administrator", Email = $"admin.{ZoneNames[z].ToLowerInvariant()}@mdms.example",
                EmployeeNumber = $"ZA-{z + 1:000}"
            });

            for (var c = 1; c <= 12; c++)
            {
                var sequence = z * 12 + c;
                var customer = new Customer
                {
                    Zone = zone, CustomerNumber = $"CUS-{sequence:0000}", FullName = $"{FirstNames[c - 1]} {ZoneNames[z]}",
                    Email = $"customer{sequence:000}@mdms.example", Phone = $"+91-90000-{sequence:0000}",
                    Address = $"{c * 12} {ZoneNames[z]} Main Road, {Regions[z]}", CreatedAt = SeedDate.AddYears(-2).AddDays(sequence)
                };
                customers.Add(customer);
                var meter = new Meter
                {
                    Customer = customer, Zone = zone, SerialNumber = $"MDM-{sequence:000000}", MeterType = sequence % 2 == 0 ? "Smart single-phase" : "Smart three-phase",
                    Status = sequence % 17 == 0 ? MeterStatus.Faulty : MeterStatus.Active, InstalledAt = SeedDate.AddYears(-1).AddDays(-sequence)
                };
                meters.Add(meter);
                if (c % 4 == 0)
                {
                    meters.Add(new Meter
                    {
                        Customer = customer,
                        Zone = zone,
                        SerialNumber = $"MDM-{sequence:000000}-B",
                        MeterType = "Smart three-phase",
                        Status = MeterStatus.Active,
                        InstalledAt = SeedDate.AddMonths(-8)
                    });
                }
                preferences.Add(new CustomerPreference { Customer = customer, Key = "notifications.email", Value = "true" });
                preferences.Add(new CustomerPreference { Customer = customer, Key = "consumption.unit", Value = "kWh" });

                decimal cumulative = 0;
                for (var month = 11; month >= 0; month--)
                {
                    var end = new DateTimeOffset(2025, 12, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(11 - month).AddMonths(1).AddTicks(-1);
                    var consumption = 90m + (sequence % 30) + (month * 2);
                    cumulative += consumption;
                    readings.Add(new MeterReading
                    {
                        Meter = meter, ReadAt = end, ConsumptionKwh = consumption, CumulativeKwh = cumulative
                    });
                    var status = month >= 3 ? BillStatus.Paid
                        : month == 2 ? BillStatus.Overdue
                        : month == 1 ? BillStatus.Pending
                        : (sequence % 4 == 0 ? BillStatus.Overdue : BillStatus.Unpaid);
                    var bill = new Bill
                    {
                        Customer = customer, BillNumber = $"BILL-{sequence:0000}-{12 - month:00}",
                        PeriodStart = end.AddMonths(-1).AddTicks(1), PeriodEnd = end,
                        IssuedAt = end.AddDays(1), DueAt = end.AddDays(15),
                        ConsumptionKwh = consumption, Amount = decimal.Round(consumption * 8.25m, 2), Status = status
                    };
                    bills.Add(bill);
                    for (var day = 0; day < 30; day++)
                    {
                        var dayConsumption = decimal.Round(consumption / 30m, 2);
                        billDays.Add(new BillDay
                        {
                            Bill = bill,
                            Date = bill.PeriodStart.AddDays(day),
                            ReadingKwh = cumulative - consumption + dayConsumption * (day + 1),
                            ConsumptionKwh = dayConsumption,
                            Cost = decimal.Round(dayConsumption * 8.25m, 2)
                        });
                    }
                }

                if (z == 0 && c == 1)
                {
                    var dailyBase = 4100m;
                    for (var day = 0; day < 30; day++)
                    {
                        var daily = 10m + (day % 7);
                        dailyBase += daily;
                        readings.Add(new MeterReading
                        {
                            Meter = meter,
                            ReadAt = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero).AddDays(day),
                            ConsumptionKwh = daily,
                            CumulativeKwh = dailyBase
                        });
                    }
                    var hourlyBase = dailyBase;
                    for (var hour = 0; hour < 24; hour++)
                    {
                        var hourly = 0.35m + (hour % 5) * 0.1m;
                        hourlyBase += hourly;
                        readings.Add(new MeterReading
                        {
                            Meter = meter,
                            ReadAt = new DateTimeOffset(2026, 12, 1, hour, 0, 0, TimeSpan.Zero),
                            ConsumptionKwh = hourly,
                            CumulativeKwh = hourlyBase
                        });
                    }
                }

                if (c % 3 == 0 || (z == 3 && c <= 4))
                    alerts.Add(new Alert
                    {
                        Meter = meter, Title = c % 2 == 0 ? "Unusual consumption detected" : "Meter communication interruption",
                        Description = "Automated monitoring flagged this meter for administrator review.",
                        Severity = c % 2 == 0 ? AlertSeverity.Medium : AlertSeverity.High,
                        Status = c % 6 == 0 ? AlertStatus.Acknowledged : AlertStatus.Open,
                        CreatedAt = SeedDate.AddDays(-c)
                    });

                notifications.Add(new Notification
                {
                    Customer = customer, Title = "Monthly bill available",
                    Message = "Your latest electricity statement is available in your account.",
                    Type = NotificationType.Bill, CreatedAt = SeedDate.AddDays(-sequence % 30), IsRead = sequence % 3 == 0
                });
            }
        }

        if (!alerts.Any(x => x.Title == "Maintenance reminder"))
        {
            alerts.Add(new Alert
            {
                Meter = meters.FirstOrDefault(),
                Title = "Maintenance reminder",
                Description = "Scheduled preventive maintenance is due for this meter.",
                Severity = AlertSeverity.Low,
                Status = AlertStatus.Open,
                CreatedAt = SeedDate.AddDays(-1)
            });
        }

        db.Zones.AddRange(zones);
        db.ZoneAdmins.AddRange(admins);
        db.Customers.AddRange(customers);
        db.Meters.AddRange(meters);
        db.MeterReadings.AddRange(readings);
        db.Bills.AddRange(bills);
        db.Alerts.AddRange(alerts);
        db.Notifications.AddRange(notifications);
        db.CustomerPreferences.AddRange(preferences);
        db.BillDays.AddRange(billDays);
        db.Settings.AddRange(
            new SystemSetting { Key = "billing.currency", Value = "INR", Description = "Currency used for bill totals.", UpdatedAt = SeedDate },
            new SystemSetting { Key = "billing.ratePerKwh", Value = "8.25", Description = "Illustrative tariff per kilowatt-hour.", UpdatedAt = SeedDate },
            new SystemSetting { Key = "reading.intervalDays", Value = "30", Description = "Target interval between meter readings.", UpdatedAt = SeedDate });
        var auditLogs = new List<AuditLog>
        {
            new() { Actor = "system", Action = "Seeded", EntityType = "Zone", EntityId = "all", Details = "Initial Phase 1 reference data created.", OccurredAt = SeedDate },
            new() { Actor = "system", Action = "Seeded", EntityType = "Billing", EntityId = "all", Details = "Illustrative historical bills and readings created.", OccurredAt = SeedDate }
        };
        for (var i = 1; i <= 28; i++)
        {
            auditLogs.Add(new AuditLog
            {
                Actor = i % 4 == 0 ? "Enterprise Administrator" : $"Zone Administrator {i % 4 + 1}",
                Action = i % 5 == 0 ? "Updated settings" : i % 3 == 0 ? "Acknowledged alert" : "Viewed report",
                EntityType = i % 5 == 0 ? "Settings" : i % 3 == 0 ? "Alert" : "Report",
                EntityId = i.ToString(),
                Details = $"Phase 1 audit activity record {i}.",
                OccurredAt = SeedDate.AddHours(-i * 7)
            });
        }
        db.AuditLogs.AddRange(auditLogs);

        db.ZoneSettings.AddRange(zones.Select((zone, index) => new ZoneSetting
        {
            Zone = zone,
            HighConsumptionThreshold = 180m + index * 10m,
            LowConsumptionThreshold = 30m,
            AbnormalReadingFrequencyDays = 3,
            InactiveMeterDurationDays = 14,
            EmailNotificationsEnabled = true,
            SmsNotificationsEnabled = index % 2 == 0
        }));
        db.EnterpriseSettings.Add(new EnterpriseSetting
        {
            DataRetentionDays = 365,
            AutoLogoutMinutes = 30,
            AuditLogRetentionDays = 365,
            TimeZone = "Asia/Kolkata",
            DefaultLanguage = "English",
            Currency = "INR",
            EmailNotificationsEnabled = true,
            SmsNotificationsEnabled = true
        });

        await db.SaveChangesAsync(ct);
    }

    public static async Task SeedHistoricalPaymentTransactionsAsync(
        ApplicationDbContext db,
        CancellationToken ct = default)
    {
        var paidBillsWithoutSuccessfulPayment = await db.Bills
            .AsNoTracking()
            .Where(bill => bill.Status == BillStatus.Paid &&
                !db.PaymentTransactions.Any(payment =>
                    payment.BillId == bill.Id &&
                    payment.Status == PaymentStatus.Succeeded))
            .OrderBy(bill => bill.Id)
            .Select(bill => new { bill.Id, bill.Amount, bill.IssuedAt })
            .ToListAsync(ct);

        foreach (var bill in paidBillsWithoutSuccessfulPayment)
        {
            db.PaymentTransactions.Add(new PaymentTransaction
            {
                BillId = bill.Id,
                ReferenceNumber = $"DEMO-{bill.Id:D6}-{Guid.NewGuid():N}",
                Amount = bill.Amount,
                Method = (PaymentMethod)(bill.Id % 3),
                Status = PaymentStatus.Succeeded,
                CreatedAt = bill.IssuedAt.AddDays(1).AddHours(bill.Id % 12)
            });
        }

        if (paidBillsWithoutSuccessfulPayment.Count > 0)
            await db.SaveChangesAsync(ct);
    }
}
