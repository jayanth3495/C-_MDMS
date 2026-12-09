namespace MDMS.Web.ViewModels;

public sealed class UserAlertsViewModel
{
    public string Title { get; set; } = "Alerts & Notifications";
    public string Subtitle { get; set; } = "Customer notifications and high-consumption alerts";
    public string? ApiPath { get; set; }
    public string? ErrorMessage { get; set; }

    public int TotalNotificationsCount { get; set; }
    public int HighConsumptionAlertCount { get; set; }
    public int UnreadCount { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalFilteredCount { get; set; }

    public string? SelectedType { get; set; }
    public bool? SelectedIsRead { get; set; }
    public string? Search { get; set; }
    public string SortBy { get; set; } = "createdAt";
    public bool SortDescending { get; set; } = true;

    public IReadOnlyList<UnifiedAlertNotificationItemViewModel> Items { get; set; } = [];
}

public sealed class UnifiedAlertNotificationItemViewModel
{
    public string ItemKey { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public int SourceId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public bool IsRead { get; set; }
    public bool CanMarkAsRead { get; set; }
    public string? MeterNumber { get; set; }
    public decimal? ConsumptionKwh { get; set; }
    public decimal? ThresholdKwh { get; set; }
    public DateOnly? PeriodStart { get; set; }
    public DateOnly? PeriodEnd { get; set; }
    public string? AlertStatus { get; set; }
    public string? AlertSeverity { get; set; }
}
