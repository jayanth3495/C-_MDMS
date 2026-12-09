
using System.Collections.Generic;

namespace MDMS.Web.ViewModels;

public sealed class UserDashboardViewModel
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;

    public int MeterCount { get; set; }
    public decimal LatestConsumptionKwh { get; set; }
    public decimal? LatestDailyConsumptionKwh { get; set; }
    public DateOnly? LatestReadingDate { get; set; }
    public int UnpaidBillCount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public int UnreadNotificationCount { get; set; }

    public string SelectedPeriod { get; set; } = "week";

    public List<ConsumptionBucketViewModel> ConsumptionBuckets { get; set; } = [];
    public List<RecentBillViewModel> RecentBills { get; set; } = [];

    public string? ErrorMessage { get; set; }
}

public sealed class ConsumptionBucketViewModel
{
    public string Label { get; set; } = string.Empty;
    public decimal ConsumptionKwh { get; set; }
    public int ReadingCount { get; set; }
}

public sealed class RecentBillViewModel
{
    public long Id { get; set; }
    public string BillNumber { get; set; } = string.Empty;
    public string PeriodStart { get; set; } = string.Empty;
    public string PeriodEnd { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string DueAt { get; set; } = string.Empty;
}
