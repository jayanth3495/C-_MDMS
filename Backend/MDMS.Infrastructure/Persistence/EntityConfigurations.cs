
using MDMS.Domain;
using MDMS.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Persistence;

internal sealed class ZoneConfiguration : IEntityTypeConfiguration<Zone>
{
    public void Configure(EntityTypeBuilder<Zone> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Region).HasMaxLength(120).IsRequired();
        b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class ZoneAdminConfiguration : IEntityTypeConfiguration<ZoneAdmin>
{
    public void Configure(EntityTypeBuilder<ZoneAdmin> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.FullName).HasMaxLength(160).IsRequired();
        b.Property(x => x.Email).HasMaxLength(254).IsRequired();
        b.Property(x => x.EmployeeNumber).HasMaxLength(30).IsRequired();
        b.HasIndex(x => x.Email).IsUnique();

        b.HasOne(x => x.Zone)
            .WithMany(x => x.Admins)
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.CustomerNumber).HasMaxLength(30).IsRequired();
        b.Property(x => x.FullName).HasMaxLength(160).IsRequired();
        b.Property(x => x.Email).HasMaxLength(254).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(30).IsRequired();
        b.Property(x => x.Address).HasMaxLength(300).IsRequired();
        b.HasIndex(x => x.CustomerNumber).IsUnique();
        b.HasIndex(x => x.Email).IsUnique();

        b.HasOne(x => x.Zone)
            .WithMany(x => x.Customers)
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MeterConfiguration : IEntityTypeConfiguration<Meter>
{
    public void Configure(EntityTypeBuilder<Meter> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.SerialNumber).HasMaxLength(40).IsRequired();
        b.Property(x => x.MeterType).HasMaxLength(40).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.SerialNumber).IsUnique();

        b.HasOne(x => x.Customer)
            .WithMany(x => x.Meters)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Zone)
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MeterReadingConfiguration : IEntityTypeConfiguration<MeterReading>
{
    public void Configure(EntityTypeBuilder<MeterReading> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.ConsumptionKwh).HasPrecision(12, 2);
        b.Property(x => x.CumulativeKwh).HasPrecision(14, 2);
        b.HasIndex(x => new { x.MeterId, x.ReadAt }).IsUnique();

        b.HasOne(x => x.Meter)
            .WithMany(x => x.Readings)
            .HasForeignKey(x => x.MeterId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BillConfiguration : IEntityTypeConfiguration<Bill>
{
    public void Configure(EntityTypeBuilder<Bill> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.BillNumber).HasMaxLength(40).IsRequired();
        b.Property(x => x.ConsumptionKwh).HasPrecision(12, 2);
        b.Property(x => x.Amount).HasPrecision(12, 2);
        b.Property(x => x.OpeningReading).HasPrecision(14, 2);
        b.Property(x => x.ClosingReading).HasPrecision(14, 2);
        b.Property(x => x.TariffPerKwh).HasPrecision(12, 4);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.BillNumber).IsUnique();
        b.HasIndex(x => new { x.MeterId, x.PeriodStart, x.PeriodEnd }).IsUnique();

        b.HasOne(x => x.Customer)
            .WithMany(x => x.Bills)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Meter)
            .WithMany(x => x.Bills)
            .HasForeignKey(x => x.MeterId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

// Phase 3 - Payment Transaction Configuration
internal sealed class PaymentTransactionConfiguration
    : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> b)
    {
        b.HasKey(x => x.Id);

        b.Property(x => x.ReferenceNumber)
            .HasMaxLength(60)
            .IsRequired();

        b.Property(x => x.Amount)
            .HasPrecision(12, 2);

        b.Property(x => x.Method)
            .HasConversion<string>()
            .HasMaxLength(20);

        b.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(20);

        b.Property(x => x.CreatedAt)
            .IsRequired();

        b.HasIndex(x => x.ReferenceNumber)
            .IsUnique();

        // Only one successful payment is allowed per bill.
        // Failed attempts can be recorded multiple times.
        b.HasIndex(x => x.BillId)
            .HasFilter("\"Status\" = 'Succeeded'")
            .IsUnique();

        b.HasIndex(x => x.CreatedAt);

        b.HasOne(x => x.Bill)
            .WithMany(x => x.PaymentTransactions)
            .HasForeignKey(x => x.BillId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(30).HasDefaultValue(AlertType.General);
        b.Property(x => x.ConsumptionKwh).HasPrecision(12, 2);
        b.Property(x => x.ThresholdKwh).HasPrecision(12, 2);
        b.Property(x => x.Title).HasMaxLength(160).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Severity).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        // Admin high-consumption evaluation: one alert per meter per calendar-day period.
        b.HasIndex(x => new { x.MeterId, x.PeriodStart, x.PeriodEnd })
            .HasDatabaseName("IX_Alerts_HighConsumption_Meter_Period")
            .IsUnique()
            .HasFilter("\"Type\" = 'HighConsumption' AND \"MeterId\" IS NOT NULL AND \"PeriodStart\" IS NOT NULL AND \"PeriodEnd\" IS NOT NULL");

        // Phase 3 zone evaluation: one alert per meter per exact evaluation window.
        // Alerts without an evaluation window keep NULLs, which PostgreSQL treats as distinct.
        b.HasIndex(x => new { x.MeterId, x.EvaluationStart, x.EvaluationEnd })
            .IsUnique()
            .HasFilter("\"MeterId\" IS NOT NULL");

        b.HasIndex(x => x.MeterId).HasDatabaseName("IX_Alerts_MeterId");

        b.HasOne(x => x.Meter)
            .WithMany()
            .HasForeignKey(x => x.MeterId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(x => x.Zone)
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Title).HasMaxLength(160).IsRequired();
        b.Property(x => x.Message).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);

        b.HasOne(x => x.Customer)
            .WithMany(x => x.Notifications)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Actor).HasMaxLength(160).IsRequired();
        b.Property(x => x.Action).HasMaxLength(100).IsRequired();
        b.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        b.Property(x => x.EntityId).HasMaxLength(100).IsRequired();
        b.Property(x => x.Details).HasMaxLength(2000).IsRequired();
        b.HasIndex(x => x.OccurredAt);
    }
}

internal sealed class SettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Key).HasMaxLength(100).IsRequired();
        b.Property(x => x.Value).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Description).HasMaxLength(300).IsRequired();
        b.HasIndex(x => x.Key).IsUnique();
    }
}

internal sealed class PreferenceConfiguration : IEntityTypeConfiguration<CustomerPreference>
{
    public void Configure(EntityTypeBuilder<CustomerPreference> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Key).HasMaxLength(100).IsRequired();
        b.Property(x => x.Value).HasMaxLength(500).IsRequired();
        b.HasIndex(x => new { x.CustomerId, x.Key }).IsUnique();

        b.HasOne(x => x.Customer)
            .WithMany(x => x.Preferences)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BillDayConfiguration : IEntityTypeConfiguration<BillDay>
{
    public void Configure(EntityTypeBuilder<BillDay> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.ReadingKwh).HasPrecision(14, 2);
        b.Property(x => x.ConsumptionKwh).HasPrecision(12, 2);
        b.Property(x => x.Cost).HasPrecision(12, 2);
        b.HasIndex(x => new { x.BillId, x.Date }).IsUnique();

        b.HasOne(x => x.Bill)
            .WithMany(x => x.BillDays)
            .HasForeignKey(x => x.BillId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ZoneSettingConfiguration : IEntityTypeConfiguration<ZoneSetting>
{
    public void Configure(EntityTypeBuilder<ZoneSetting> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.HighConsumptionThreshold).HasPrecision(12, 2);
        b.Property(x => x.LowConsumptionThreshold).HasPrecision(12, 2);
        b.HasIndex(x => x.ZoneId).IsUnique();

        b.HasOne(x => x.Zone)
            .WithOne()
            .HasForeignKey<ZoneSetting>(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class EnterpriseSettingConfiguration : IEntityTypeConfiguration<EnterpriseSetting>
{
    public void Configure(EntityTypeBuilder<EnterpriseSetting> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.TimeZone).HasMaxLength(100).IsRequired();
        b.Property(x => x.DefaultLanguage).HasMaxLength(30).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
    }
}

internal sealed class ImportJobConfiguration : IEntityTypeConfiguration<ImportJob>
{
    public void Configure(EntityTypeBuilder<ImportJob> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Actor).HasMaxLength(160).IsRequired();
        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.HasIndex(x => new { x.ZoneId, x.CreatedAt });

        b.HasOne(x => x.Zone)
            .WithMany()
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ImportRowConfiguration : IEntityTypeConfiguration<ImportRow>
{
    public void Configure(EntityTypeBuilder<ImportRow> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ErrorMessage).HasMaxLength(1000);
        b.HasIndex(x => new { x.ImportJobId, x.RowNumber }).IsUnique();

        b.HasOne(x => x.ImportJob)
            .WithMany(x => x.Rows)
            .HasForeignKey(x => x.ImportJobId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne<Meter>()
            .WithMany()
            .HasForeignKey(x => x.MeterId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class BulkCommandRequestConfiguration : IEntityTypeConfiguration<BulkCommandRequest>
{
    public void Configure(EntityTypeBuilder<BulkCommandRequest> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.CommandType).HasConversion<string>().HasMaxLength(30);
        b.HasIndex(x => new { x.ZoneId, x.RequestedAt });
        b.HasOne(x => x.Zone).WithMany().HasForeignKey(x => x.ZoneId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BulkMeterCommandConfiguration : IEntityTypeConfiguration<BulkMeterCommand>
{
    public void Configure(EntityTypeBuilder<BulkMeterCommand> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Result).HasMaxLength(4000);
        b.HasIndex(x => new { x.RequestId, x.MeterId }).IsUnique();
        b.HasOne(x => x.Request).WithMany(x => x.Commands).HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Meter).WithMany(x => x.BulkCommands).HasForeignKey(x => x.MeterId).OnDelete(DeleteBehavior.Restrict);
    }
}
