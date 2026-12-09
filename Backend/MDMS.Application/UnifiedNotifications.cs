using System.Globalization;
using MDMS.Domain;

namespace MDMS.Application;

/// <summary>Composes, filters, searches, sorts, and pages unified End User notifications and high-consumption alerts.</summary>
public static class UnifiedNotificationBuilder
{
    public const string SourceNotification = "Notification";
    public const string SourceAlert = "Alert";
    public const string CategoryHighConsumption = "HighConsumption";

    public static UnifiedNotificationsResponse Build(
        IEnumerable<NotificationResponse> notifications,
        IEnumerable<AlertResponse> highConsumptionAlerts,
        int page,
        int pageSize,
        string? type = null,
        bool? isRead = null,
        string? search = null,
        string? sortBy = null,
        bool sortDescending = true)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var distinctNotifications = notifications
            .GroupBy(x => x.Id)
            .Select(g => g.First())
            .Select(MapNotification);

        var distinctAlerts = highConsumptionAlerts
            .Where(x => x.Type == AlertType.HighConsumption)
            .GroupBy(x => x.Id)
            .Select(g => g.First())
            .Select(MapHighConsumptionAlert);

        var allItems = distinctNotifications
            .Concat(distinctAlerts)
            .ToList();

        var summary = new UnifiedNotificationSummary(
            TotalCount: allItems.Count,
            HighConsumptionAlertCount: allItems.Count(x => x.Category == CategoryHighConsumption),
            UnreadCount: allItems.Count(x => !x.IsRead));

        IEnumerable<UnifiedNotificationItemResponse> filtered = allItems;

        var normalizedCategory = NormalizeCategoryFilter(type);
        if (normalizedCategory is not null)
        {
            filtered = string.Equals(normalizedCategory, CategoryHighConsumption, StringComparison.OrdinalIgnoreCase)
                ? filtered.Where(x =>
                    string.Equals(x.Category, CategoryHighConsumption, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(x.Category, nameof(NotificationType.Alert), StringComparison.OrdinalIgnoreCase))
                : filtered.Where(x => string.Equals(x.Category, normalizedCategory, StringComparison.OrdinalIgnoreCase));
        }

        if (isRead.HasValue)
        {
            filtered = filtered.Where(x => x.IsRead == isRead.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(x => MatchesSearch(x, term));
        }

        var ordered = ApplySort(filtered, sortBy, sortDescending).ToList();
        var totalFiltered = ordered.Count;
        var pagedItems = ordered
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToList();

        return new UnifiedNotificationsResponse(
            pagedItems,
            normalizedPage,
            normalizedPageSize,
            totalFiltered,
            summary);
    }

    public static string? NormalizeCategoryFilter(string? type)
    {
        if (string.IsNullOrWhiteSpace(type))
            return null;

        var compact = type.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        return compact.ToLowerInvariant() switch
        {
            "all" => null,
            "highconsumption" => CategoryHighConsumption,
            "bill" => nameof(NotificationType.Bill),
            "system" => nameof(NotificationType.System),
            "alert" => nameof(NotificationType.Alert),
            _ => type.Trim()
        };
    }

    private static UnifiedNotificationItemResponse MapNotification(NotificationResponse notification) =>
        new(
            ItemKey: $"notification-{notification.Id}",
            SourceType: SourceNotification,
            SourceId: notification.Id,
            Category: notification.Type.ToString(),
            Title: notification.Title,
            Message: StripDemoNotificationPrefix(notification.Message),
            CreatedAt: notification.CreatedAt,
            IsRead: notification.IsRead,
            CanMarkAsRead: !notification.IsRead);

    public static string StripDemoNotificationPrefix(string? message)
    {
        if (string.IsNullOrEmpty(message))
            return string.Empty;

        const string prefix = "Demo notification:";
        var trimmedStart = message.TrimStart();
        if (trimmedStart.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return trimmedStart[prefix.Length..].TrimStart();

        return message;
    }

    private static UnifiedNotificationItemResponse MapHighConsumptionAlert(AlertResponse alert) =>
        new(
            ItemKey: $"alert-{alert.Id}",
            SourceType: SourceAlert,
            SourceId: alert.Id,
            Category: CategoryHighConsumption,
            Title: alert.Title,
            Message: alert.Description,
            CreatedAt: alert.CreatedAt,
            IsRead: alert.Status != AlertStatus.Open,
            CanMarkAsRead: false,
            MeterNumber: alert.MeterSerialNumber,
            ConsumptionKwh: alert.ConsumptionKwh,
            ThresholdKwh: alert.ThresholdKwh,
            PeriodStart: alert.PeriodStart,
            PeriodEnd: alert.PeriodEnd,
            AlertStatus: alert.Status,
            AlertSeverity: alert.Severity);

    private static bool MatchesSearch(UnifiedNotificationItemResponse item, string term)
    {
        if (item.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            item.Message.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            item.Category.Contains(term, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(item.MeterNumber) &&
            item.MeterNumber.Contains(term, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (item.PeriodStart is DateOnly start && item.PeriodEnd is DateOnly end)
        {
            var periodLabel = $"{start.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} {end.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)}";
            if (periodLabel.Contains(term, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static IOrderedEnumerable<UnifiedNotificationItemResponse> ApplySort(
        IEnumerable<UnifiedNotificationItemResponse> items,
        string? sortBy,
        bool sortDescending)
    {
        var key = sortBy?.Trim().ToLowerInvariant();
        var primary = (key, sortDescending) switch
        {
            ("title", true) => items.OrderByDescending(x => x.Title, StringComparer.OrdinalIgnoreCase),
            ("title", false) => items.OrderBy(x => x.Title, StringComparer.OrdinalIgnoreCase),
            ("type" or "category", true) => items.OrderByDescending(x => x.Category, StringComparer.OrdinalIgnoreCase),
            ("type" or "category", false) => items.OrderBy(x => x.Category, StringComparer.OrdinalIgnoreCase),
            ("read" or "isread" or "status", true) => items.OrderByDescending(x => x.IsRead),
            ("read" or "isread" or "status", false) => items.OrderBy(x => x.IsRead),
            (_, false) => items.OrderBy(x => x.CreatedAt),
            _ => items.OrderByDescending(x => x.CreatedAt)
        };

        return primary
            .ThenByDescending(x => x.CreatedAt)
            .ThenBy(x => x.SourceType, StringComparer.Ordinal)
            .ThenBy(x => x.SourceId);
    }
}
