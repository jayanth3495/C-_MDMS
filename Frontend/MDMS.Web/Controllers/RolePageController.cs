using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MDMS.Web.Services.ApiClient;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Controllers;

internal static class ApiPageQuery
{
    public static string Build(string path, int page, int pageSize, params (string Key, object? Value)[] filters)
    {
        var query = new Dictionary<string, string?>
        {
            ["page"] = Math.Max(1, page).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["pageSize"] = Math.Clamp(pageSize, 1, 100).ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
        foreach (var (key, value) in filters)
        {
            if (value is null) continue;
            query[key] = value switch
            {
                bool boolean => boolean.ToString().ToLowerInvariant(),
                DateOnly date => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                IFormattable formattable => formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
                _ => value.ToString()
            };
        }
        return Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(path, query);
    }
}

 [Authorize(Roles = "End-user")]
public sealed class UserController(MdmsApiClient api) : Controller
{
   
[Route("/user/dashboard")]
public async Task<IActionResult> Dashboard(
    string period = "week",
    CancellationToken ct = default)
{
    period = period.Trim().ToLowerInvariant();

    if (period is not ("day" or "week" or "month" or "year"))
    {
        period = "week";
    }

    // Use the India calendar date (UTC+05:30) so the requested range matches the
    // API's consumption report boundaries, including between 18:30 and 24:00 UTC.
    var today = DateOnly.FromDateTime(DateTime.UtcNow.AddMinutes(330));

    var startDate = period switch
    {
        "day" => today,
        "week" => today.AddDays(-6),
        "month" => new DateOnly(today.Year, today.Month, 1),
        "year" => new DateOnly(today.Year, 1, 1),
        _ => today.AddDays(-6)
    };

    var endDate = period switch
{
    "day" => today,
    "week" => today,
    "month" => new DateOnly(
        today.Year,
        today.Month,
        DateTime.DaysInMonth(today.Year, today.Month)),
    "year" => new DateOnly(today.Year, 12, 31),
    _ => today
};

    ViewData["Role"] = "end-user";
    ViewData["Title"] = "Dashboard";

    var model = new UserDashboardViewModel
    {
        SelectedPeriod = period
    };

    // Read JSON properties without depending on property-name casing.
    static bool TryReadProperty(
        JsonElement element,
        string propertyName,
        out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(
                    property.Name,
                    propertyName,
                    StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    static string ReadString(JsonElement element, string propertyName)
    {
        if (!TryReadProperty(element, propertyName, out var value))
            return string.Empty;

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? string.Empty,
            JsonValueKind.Number => value.ToString(),
            _ => string.Empty
        };
    }

    static int ReadInt(JsonElement element, string propertyName)
    {
        if (!TryReadProperty(element, propertyName, out var value))
            return 0;

        if (value.ValueKind == JsonValueKind.Number &&
            value.TryGetInt32(out var number))
            return number;

        return int.TryParse(
            value.ToString(),
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,
            out var parsed) ? parsed : 0;
    }

    static long ReadLong(JsonElement element, string propertyName)
    {
        if (!TryReadProperty(element, propertyName, out var value))
            return 0;

        if (value.ValueKind == JsonValueKind.Number &&
            value.TryGetInt64(out var number))
            return number;

        return long.TryParse(
            value.ToString(),
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,
            out var parsed) ? parsed : 0;
    }

    static decimal ReadDecimal(JsonElement element, string propertyName)
    {
        if (!TryReadProperty(element, propertyName, out var value))
            return 0;

        if (value.ValueKind == JsonValueKind.Number &&
            value.TryGetDecimal(out var number))
            return number;

        return decimal.TryParse(
            value.ToString(),
            System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture,
            out var parsed) ? parsed : 0;
    }

    // 1. Load customer dashboard information.
    var dashboardData = await api.GetAsync(
        "/api/dashboard/end-user",
        ct);

    if (dashboardData is not { ValueKind: JsonValueKind.Object } dashboard)
    {
        model.ErrorMessage =
            "Dashboard information could not be loaded. Please try again.";

        return View("~/Views/User/Dashboard.cshtml", model);
    }

    model.CustomerId = ReadInt(dashboard, "customerId");
    model.CustomerName = ReadString(dashboard, "customerName");
    model.MeterCount = ReadInt(dashboard, "meterCount");
    model.LatestConsumptionKwh =
        ReadDecimal(dashboard, "latestConsumptionKwh");
    model.UnpaidBillCount = ReadInt(dashboard, "unpaidBillCount");
    model.OutstandingAmount = ReadDecimal(dashboard, "outstandingAmount");
    model.UnreadNotificationCount =
        ReadInt(dashboard, "unreadNotificationCount");

    // Latest day's consumption summed across all of the customer's meters (null when no readings exist).
    if (TryReadProperty(dashboard, "latestDailyConsumptionKwh", out var latestDaily) &&
        latestDaily.ValueKind == JsonValueKind.Number &&
        latestDaily.TryGetDecimal(out var latestDailyValue))
    {
        model.LatestDailyConsumptionKwh = latestDailyValue;
    }

    if (DateOnly.TryParseExact(
            ReadString(dashboard, "latestReadingDate"),
            "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None,
            out var latestReadingDate))
    {
        model.LatestReadingDate = latestReadingDate;
    }

    // 2. Map recent bills.
    if (TryReadProperty(dashboard, "recentBills", out var bills) &&
        bills.ValueKind == JsonValueKind.Array)
    {
        model.RecentBills = bills.EnumerateArray()
            .Select(bill => new RecentBillViewModel
            {
                Id = ReadLong(bill, "id"),
                BillNumber = ReadString(bill, "billNumber"),
                PeriodStart = ReadString(bill, "periodStart"),
                PeriodEnd = ReadString(bill, "periodEnd"),
                Amount = ReadDecimal(bill, "amount"),
                Status = ReadString(bill, "status"),
                DueAt = ReadString(bill, "dueAt")
            })
            .ToList();
    }

    // 3. Load consumption report for the selected period.
    var reportPath = ApiPageQuery.Build(
        "/api/reports/consumption",
        1,
        1,
        ("period", period),
        ("startDate", startDate),
        ("endDate", endDate));

    var reportData = await api.GetAsync(reportPath, ct);

    if (reportData is { ValueKind: JsonValueKind.Object } report &&
        TryReadProperty(report, "buckets", out var buckets) &&
        buckets.ValueKind == JsonValueKind.Array)
    {
        model.ConsumptionBuckets = buckets.EnumerateArray()
            .Select(bucket => new ConsumptionBucketViewModel
            {
                Label = ReadString(bucket, "label"),
                ConsumptionKwh = ReadDecimal(bucket, "consumptionKwh"),
                ReadingCount = ReadInt(bucket, "readingCount")
            })
            .ToList();
    }
    else
    {
        model.ErrorMessage =
            "Customer information loaded, but consumption analytics could not be loaded.";
    }

    return View("~/Views/User/Dashboard.cshtml", model);
}

    [Route("/user/bills")]
    public Task<IActionResult> Bills(int page = 1, int pageSize = 10, string? search = null, string? status = null,
        int? month = null, int? year = null, string? sortBy = null, bool sortDescending = false, CancellationToken ct = default) =>
        Page("Bills & Payments", "Billing history and balances",
            ApiPageQuery.Build("/api/bills", page, pageSize, ("search", search), ("status", status), ("month", month), ("year", year), ("sortBy", sortBy), ("sortDescending", sortDescending)), "end-user", ct);
    // Dedicated End User Bill Details page.
    // Return the dedicated Razor view rather than the generic ContentPage.
    [Route("/user/bills/{id:long}")]
    public async Task<IActionResult> BillDetails(int id, CancellationToken ct)
    {
        ViewData["Role"] = "end-user";
        ViewData["Title"] = "Bill Details";

        var data = await api.GetAsync($"/api/bills/{id}", ct);

        if (data is not { ValueKind: JsonValueKind.Object } json)
        {
            return View("~/Views/User/BillDetails.cshtml",
                new UserBillDetailsViewModel
                {
                    ErrorMessage = "Bill details could not be loaded. Please try again."
                });
        }

        static bool TryReadBillProperty(JsonElement element, string propertyName, out JsonElement value)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                    {
                        value = property.Value;
                        return true;
                    }
                }
            }

            value = default;
            return false;
        }

        static string ReadBillString(JsonElement element, string propertyName)
        {
            if (!TryReadBillProperty(element, propertyName, out var value) ||
                value.ValueKind == JsonValueKind.Null)
                return string.Empty;

            return value.ValueKind == JsonValueKind.String
                ? value.GetString() ?? string.Empty
                : value.ToString();
        }

        static int ReadBillInt(JsonElement element, string propertyName)
        {
            if (!TryReadBillProperty(element, propertyName, out var value))
                return 0;

            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
                return number;

            return int.TryParse(value.ToString(),
                System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,
                out var parsed) ? parsed : 0;
        }

        static decimal ReadBillDecimal(JsonElement element, string propertyName)
        {
            if (!TryReadBillProperty(element, propertyName, out var value))
                return 0m;

            if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
                return number;

            return decimal.TryParse(value.ToString(),
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture,
                out var parsed) ? parsed : 0m;
        }

        static decimal? ReadBillNullableDecimal(JsonElement element, string propertyName) =>
            TryReadBillProperty(element, propertyName, out var value) &&
            value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number)
                ? number
                : null;

        static string? ReadBillNullableString(JsonElement element, string propertyName) =>
            TryReadBillProperty(element, propertyName, out var value) &&
            value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
                ? value.GetString()
                : null;

        static DateTimeOffset ReadBillDate(JsonElement element, string propertyName)
        {
            if (!TryReadBillProperty(element, propertyName, out var value) ||
                value.ValueKind != JsonValueKind.String)
                return DateTimeOffset.MinValue;

            return DateTimeOffset.TryParse(value.GetString(),
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind,
                out var parsed) ? parsed : DateTimeOffset.MinValue;
        }

        var model = new UserBillDetailsViewModel
        {
            Id = ReadBillInt(json, "id"),
            CustomerId = ReadBillInt(json, "customerId"),
            CustomerName = ReadBillString(json, "customerName"),
            BillNumber = ReadBillString(json, "billNumber"),
            PeriodStart = ReadBillDate(json, "periodStart"),
            PeriodEnd = ReadBillDate(json, "periodEnd"),
            IssuedAt = ReadBillDate(json, "issuedAt"),
            DueAt = ReadBillDate(json, "dueAt"),
            ConsumptionKwh = ReadBillDecimal(json, "consumptionKwh"),
            Amount = ReadBillDecimal(json, "amount"),
            Status = ReadBillString(json, "status"),
            MeterNumber = ReadBillNullableString(json, "meterNumber"),
            OpeningReading = ReadBillNullableDecimal(json, "openingReading"),
            ClosingReading = ReadBillNullableDecimal(json, "closingReading"),
            TariffPerKwh = ReadBillNullableDecimal(json, "tariffPerKwh")
        };

        var paymentHistory = await api.GetAsync($"/api/bills/{model.Id}/payments", ct);
        if (paymentHistory is { ValueKind: JsonValueKind.Array } history)
        {
            model.PaymentHistory = history.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.Object)
                .Select(item => new PaymentHistoryItemViewModel
                {
                    ReferenceNumber = ReadBillString(item, "referenceNumber"),
                    Amount = ReadBillDecimal(item, "amount"),
                    Method = ReadBillString(item, "method"),
                    Status = ReadBillString(item, "status"),
                    CreatedAt = ReadBillDate(item, "createdAt")
                })
                .ToList();
        }
        else
        {
            model.PaymentHistoryError = "Payment history could not be loaded. Please refresh to try again.";
        }

        if (model.Id == 0)
            model.ErrorMessage = "The requested bill could not be found.";

        return View("~/Views/User/BillDetails.cshtml", model);
    }

    [HttpPost("/user/bills/{id:int}/payments/mock"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MakeMockPayment(
        int id,
        [FromForm] string? method,
        CancellationToken ct)
    {
        if (method is not ("UPI" or "Card" or "NetBanking"))
            return BadRequest(new { message = "Select a valid payment method." });

        var request = JsonSerializer.SerializeToElement(new { method });
        var result = await api.WriteJsonAsync(
            HttpMethod.Post,
            $"/api/bills/{id}/payments/mock",
            request,
            ct);

        var message = result.StatusCode switch
        {
            409 => "This bill has already been paid.",
            404 => "This bill could not be found.",
            400 => result.Error ?? "The payment request was rejected.",
            _ when !result.Succeeded => result.Error ?? "The payment could not be processed. Please try again.",
            _ => null
        };

        return StatusCode(result.StatusCode, new
        {
            succeeded = result.Succeeded,
            statusCode = result.StatusCode,
            message,
            body = result.Body
        });
    }
    [Route("/user/meters")]
    public Task<IActionResult> MeterData(int page = 1, int pageSize = 25, string? search = null, string? status = null,
        string? sortBy = null, bool sortDescending = false, CancellationToken ct = default) =>
        Page("Meter Data", "Usage readings and trends",
            ApiPageQuery.Build("/api/meters", page, pageSize, ("search", search), ("status", status), ("sortBy", sortBy), ("sortDescending", sortDescending)), "end-user", ct);
    [Route("/user/alerts")]
    public async Task<IActionResult> Alerts(
        int page = 1,
        int pageSize = 25,
        string? type = null,
        bool? isRead = null,
        string? search = null,
        string? sortBy = null,
        bool sortDescending = true,
        CancellationToken ct = default)
    {
        var normalizedType = string.IsNullOrWhiteSpace(type) ? null : type.Trim();
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var normalizedSortBy = sortBy?.Trim().ToLowerInvariant() switch
        {
            "type" or "category" => "type",
            "title" => "title",
            "isread" or "read" or "status" => "isRead",
            _ => "createdAt"
        };

        var unifiedPath = ApiPageQuery.Build(
            "/api/notifications/unified",
            page,
            pageSize,
            ("type", normalizedType),
            ("isRead", isRead),
            ("search", normalizedSearch),
            ("sortBy", normalizedSortBy),
            ("sortDescending", sortDescending));

        var data = await api.GetAsync(unifiedPath, ct);
        ViewData["Role"] = "end-user";
        ViewData["Title"] = "Alerts & Notifications";

        var model = new UserAlertsViewModel
        {
            ApiPath = unifiedPath,
            SelectedType = normalizedType,
            SelectedIsRead = isRead,
            Search = normalizedSearch,
            SortBy = normalizedSortBy,
            SortDescending = sortDescending
        };

        if (data is not { ValueKind: JsonValueKind.Object } json)
        {
            model.ErrorMessage = "The Backend API is unavailable or returned no data.";
            return View("~/Views/User/Alerts.cshtml", model);
        }

        static bool TryReadProp(JsonElement element, string name, out JsonElement value)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in element.EnumerateObject())
                {
                    if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        value = prop.Value;
                        return true;
                    }
                }
            }
            value = default;
            return false;
        }

        static string ReadString(JsonElement element, string name) =>
            TryReadProp(element, name, out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString() ?? string.Empty
                : string.Empty;

        static string? ReadNullableString(JsonElement element, string name) =>
            TryReadProp(element, name, out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString()
                : null;

        static int ReadInt(JsonElement element, string name, int fallback = 0) =>
            TryReadProp(element, name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n)
                ? n
                : fallback;

        static bool ReadBool(JsonElement element, string name) =>
            TryReadProp(element, name, out var v) && v.ValueKind == JsonValueKind.True;

        static decimal? ReadNullableDecimal(JsonElement element, string name)
        {
            if (!TryReadProp(element, name, out var v))
                return null;
            if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d))
                return d;
            if (v.ValueKind == JsonValueKind.String &&
                decimal.TryParse(v.GetString(), System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                return parsed;
            return null;
        }

        static DateTimeOffset ReadDateTimeOffset(JsonElement element, string name) =>
            TryReadProp(element, name, out var v) && v.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(v.GetString(), System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind, out var dto)
                ? dto
                : DateTimeOffset.MinValue;

        static DateOnly? ReadNullableDateOnly(JsonElement element, string name)
        {
            if (!TryReadProp(element, name, out var v) || v.ValueKind != JsonValueKind.String)
                return null;
            var raw = v.GetString();
            if (DateOnly.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var d))
                return d;
            if (DateTimeOffset.TryParse(raw, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind, out var dto))
                return DateOnly.FromDateTime(dto.UtcDateTime);
            return null;
        }

        model.Page = ReadInt(json, "page", Math.Max(1, page));
        model.PageSize = ReadInt(json, "pageSize", Math.Clamp(pageSize, 1, 100));
        model.TotalFilteredCount = ReadInt(json, "totalCount", 0);

        if (TryReadProp(json, "summary", out var summary) && summary.ValueKind == JsonValueKind.Object)
        {
            model.TotalNotificationsCount = ReadInt(summary, "totalCount");
            model.HighConsumptionAlertCount = ReadInt(summary, "highConsumptionAlertCount");
            model.UnreadCount = ReadInt(summary, "unreadCount");
        }

        if (TryReadProp(json, "items", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            model.Items = items.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.Object)
                .Select(item => new UnifiedAlertNotificationItemViewModel
                {
                    ItemKey = ReadString(item, "itemKey"),
                    SourceType = ReadString(item, "sourceType"),
                    SourceId = ReadInt(item, "sourceId"),
                    Category = ReadString(item, "category"),
                    Title = ReadString(item, "title"),
                    Message = ReadString(item, "message"),
                    CreatedAt = ReadDateTimeOffset(item, "createdAt"),
                    IsRead = ReadBool(item, "isRead"),
                    CanMarkAsRead = ReadBool(item, "canMarkAsRead"),
                    MeterNumber = ReadNullableString(item, "meterNumber"),
                    ConsumptionKwh = ReadNullableDecimal(item, "consumptionKwh"),
                    ThresholdKwh = ReadNullableDecimal(item, "thresholdKwh"),
                    PeriodStart = ReadNullableDateOnly(item, "periodStart"),
                    PeriodEnd = ReadNullableDateOnly(item, "periodEnd"),
                    AlertStatus = ReadNullableString(item, "alertStatus"),
                    AlertSeverity = ReadNullableString(item, "alertSeverity")
                })
                .ToList();
        }

        return View("~/Views/User/Alerts.cshtml", model);
    }
    [Route("/user/profile")]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        var data = await api.GetAsync("/api/settings/profile", ct);
        ViewData["Role"] = "end-user";
        return View("ProfileSettings", ReadProfile(data));
    }

    [HttpPost("/user/profile"), ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(ProfileSettingsViewModel model, CancellationToken ct)
    {
        // Full name, email and phone are read-only for End Users: posted values for them are ignored and
        // the stored values are sent back unchanged, so only the address can be edited here.
        ModelState.Remove(nameof(ProfileSettingsViewModel.FullName));
        ModelState.Remove(nameof(ProfileSettingsViewModel.Phone));
        var profile = ReadProfile(await api.GetAsync("/api/settings/profile", ct));
        ViewData["Role"] = "end-user";
        if (profile.ErrorMessage is not null)
            return View("ProfileSettings", profile);

        profile.Address = model.Address;
        if (!ModelState.IsValid)
        {
            profile.ErrorMessage = "Profile changes were not saved. Correct the highlighted fields and try again.";
            return View("ProfileSettings", profile);
        }
        if (!await api.PutStatusAsync("/api/settings/profile", new { profile.FullName, profile.Phone, model.Address }, ct))
            profile.ErrorMessage = "Profile changes could not be saved.";
        else profile.Message = "Profile updated.";
        return View("ProfileSettings", profile);
    }

    [HttpPost("/user/profile/preferences"), ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePreferences(NotificationPreferencesViewModel model, CancellationToken ct)
    {
        var saved = await api.PutStatusAsync(
            "/api/settings/preferences",
            new { model.EmailNotificationsEnabled, model.SmsNotificationsEnabled },
            ct);
        var profile = ReadProfile(await api.GetAsync("/api/settings/profile", ct));
        ModelState.Remove(nameof(NotificationPreferencesViewModel.EmailNotificationsEnabled));
        ModelState.Remove(nameof(NotificationPreferencesViewModel.SmsNotificationsEnabled));
        ViewData["Role"] = "end-user";

        if (profile.ErrorMessage is not null)
        {
            profile.ErrorMessage = saved
                ? "Notification preferences were saved, but profile information could not be reloaded."
                : "Notification preferences could not be saved, and profile information could not be reloaded.";
        }
        else if (saved)
        {
            profile.Message = "Notification preferences updated.";
        }
        else
        {
            profile.ErrorMessage = "Notification preferences could not be saved.";
        }

        return View("ProfileSettings", profile);
    }

    [HttpPost("/user/profile/password"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model, CancellationToken ct)
    {
        var profile = ReadProfile(await api.GetAsync("/api/settings/profile", ct));
        if (!ModelState.IsValid || model.NewPassword != model.ConfirmPassword)
            profile.ErrorMessage = "Check the password fields and make sure the new passwords match.";
        else if (!await api.PostStatusAsync("/api/auth/change-password", new { model.CurrentPassword, model.NewPassword }, ct))
            profile.ErrorMessage = "Password was not changed. Check your current password and the password policy.";
        else profile.Message = "Password changed.";
        ViewData["Role"] = "end-user";
        return View("ProfileSettings", profile);
    }

    private static ProfileSettingsViewModel ReadProfile(JsonElement? value)
    {
        if (value is not { ValueKind: JsonValueKind.Object } json) return new() { ErrorMessage = "Profile data could not be loaded from the API." };
        var user = json.TryGetProperty("user", out var userValue) ? userValue : default;
        string ReadString(JsonElement source, string name) => source.ValueKind == JsonValueKind.Object && source.TryGetProperty(name, out var property) ? property.GetString() ?? string.Empty : string.Empty;
        string? ReadOptional(JsonElement source, string name) => source.ValueKind == JsonValueKind.Object && source.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
        bool ReadBool(string name) => json.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.True;
        return new ProfileSettingsViewModel
        {
            FullName = ReadString(user, "fullName"), Email = ReadString(user, "email"),
            Phone = ReadOptional(json, "phone"), Address = ReadOptional(json, "address"),
            EmailNotificationsEnabled = ReadBool("emailNotificationsEnabled"), SmsNotificationsEnabled = ReadBool("smsNotificationsEnabled")
        };
    }
    
    private async Task<IActionResult> Page(string title, string subtitle, string path, string role, CancellationToken ct) =>
        await PageResult(title, subtitle, path, role, ct);

    private async Task<IActionResult> PageResult(string title, string subtitle, string path, string role, CancellationToken ct)
    {
        var data = await api.GetAsync(path, ct);
        ViewData["Role"] = role;
        return View("ContentPage", new PageViewModel
        {
            Title = title,
            Subtitle = subtitle,
            ApiPath = path,
            Data = data,
            ErrorMessage = data is null ? "The Backend API is unavailable or returned no data." : null
        });
    }
}

 [Authorize(Roles = "Zone Admin")]
public sealed class ZoneController(MdmsApiClient api) : Controller
{
    private const string ZonesApiPath = "/api/zones?page=1&pageSize=100";

    [Route("/zone/dashboard")]
    public Task<IActionResult> Dashboard(int? zoneId, CancellationToken ct) =>
        ApiPage("Dashboard", "Zone overview", "/api/dashboards/zone-phase3", zoneId, ct);

    [Route("/zone/meters")]
    public async Task<IActionResult> Meters(int? zoneId, int page = 1, int pageSize = 25, string? search = null, string? status = null,
        string? sortBy = null, bool sortDescending = false, CancellationToken ct = default) =>
        await LoadMeters(zoneId, page, pageSize, search, status, sortBy, sortDescending, ct);

    private async Task<IActionResult> LoadMeters(int? zoneId, int page, int pageSize, string? search, string? status, string? sortBy, bool sortDescending, CancellationToken ct)
    {
        ViewData["MeterImportSummary"] = TempData["MeterImportSummary"];
        var stagedId = TempData["MeterImportJobId"] as string;
        if (Guid.TryParse(stagedId, out var jobId))
        {
            ViewData["MeterImportJobId"] = jobId;
            var serializedErrors = HttpContext.Session.GetString($"meter-import-preview-errors:{jobId:N}");
            ViewData["MeterImportErrors"] = serializedErrors is null ? Array.Empty<string>() :
                System.Text.Json.JsonSerializer.Deserialize<string[]>(serializedErrors) ?? [];
        }
        return await ApiPage("Meter Management", "Meters in the selected zone",
            ApiPageQuery.Build("/api/meters", page, pageSize, ("search", search), ("status", status), ("sortBy", sortBy), ("sortDescending", sortDescending)), zoneId, ct);
    }

    [HttpPost("/zone/meters/import"), ValidateAntiForgeryToken, RequestSizeLimit(5_500_000)]
    public async Task<IActionResult> ImportMeters(IFormFile file, int? zoneId, CancellationToken ct) =>
        await PreviewImport(file, zoneId, "meters", "MeterImport", "/zone/meters", ct);

    [HttpPost("/zone/meters/import/confirm"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmMeterImport(Guid jobId, int? zoneId, CancellationToken ct) =>
        await ConfirmImport(jobId, zoneId, "meters", "MeterImport", "/zone/meters", ct);

    private async Task<IActionResult> PreviewImport(IFormFile file, int? zoneId, string kind, string key, string redirect, CancellationToken ct)
    {
        if (file is null || file.Length == 0) TempData[$"{key}Summary"] = "Choose a CSV file before importing.";
        else
        {
            var result = await api.PostFileAsync($"/api/imports/{kind}/preview", file, ct);
            if (result is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty("jobId", out var job) && Guid.TryParse(job.GetString(), out var jobId) &&
                value.TryGetProperty("validCount", out var valid) && value.TryGetProperty("invalidCount", out var invalid))
            {
                TempData[$"{key}JobId"] = jobId.ToString("D");
                TempData[$"{key}Summary"] = $"Preview ready: {valid.GetInt32()} valid, {invalid.GetInt32()} invalid. Review and confirm to import the valid rows.";
                var previewErrors = value.TryGetProperty("rows", out var rows) && rows.ValueKind == JsonValueKind.Array
                    ? rows.EnumerateArray().Where(row => row.TryGetProperty("valid", out var isValid) && isValid.ValueKind == JsonValueKind.False)
                        .Select(row => $"Row {row.GetProperty("row").GetInt32()}: {row.GetProperty("error").GetString()}").ToArray()
                    : [];
                HttpContext.Session.SetString($"{kind}-preview-errors:{jobId:N}", System.Text.Json.JsonSerializer.Serialize(previewErrors));
            }
            else TempData[$"{key}Summary"] = "Import preview could not be created. Check the CSV format and API availability.";
        }
        return Redirect(zoneId.HasValue ? $"{redirect}?zoneId={zoneId.Value}" : redirect);
    }

    private async Task<IActionResult> ConfirmImport(Guid jobId, int? zoneId, string kind, string key, string redirect, CancellationToken ct)
    {
        var result = await api.PostJsonAsync<JsonElement>($"/api/imports/{kind}/{jobId:D}/commit", new { }, ct);
        HttpContext.Session.Remove($"{kind}-preview-errors:{jobId:N}");
        if (result is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty("importedCount", out var imported) && value.TryGetProperty("failedCount", out var failed))
            TempData[$"{key}Summary"] = $"Import complete: {imported.GetInt32()} imported, {failed.GetInt32()} failed. Details are recorded in the import audit.";
        else TempData[$"{key}Summary"] = "Import could not be committed. The preview may have expired; upload the file again.";
        return Redirect(zoneId.HasValue ? $"{redirect}?zoneId={zoneId.Value}" : redirect);
    }

    [Route("/zone/meters/{id}")]
    public Task<IActionResult> MeterDetails(int id, int? zoneId, CancellationToken ct) =>
        ApiPage("Meter Details", $"Meter {id}", $"/api/meters/{id}", zoneId, ct);

    [Route("/zone/users")]
    public async Task<IActionResult> Users(int? zoneId, int page = 1, int pageSize = 25, string? search = null, bool? isActive = null,
        string? sortBy = null, bool sortDescending = false, CancellationToken ct = default)
    {
        ViewData["ImportSummary"] = TempData["CustomerImportSummary"];
        var stagedId = TempData["CustomerImportJobId"] as string;
        if (Guid.TryParse(stagedId, out var jobId))
        {
            ViewData["CustomerImportJobId"] = jobId;
            var serializedErrors = HttpContext.Session.GetString($"import-preview-errors:{jobId:N}");
            ViewData["CustomerImportErrors"] = serializedErrors is null ? Array.Empty<string>() :
                System.Text.Json.JsonSerializer.Deserialize<string[]>(serializedErrors) ?? [];
        }
        return await ApiPage("User Management", "Customers in the selected zone",
            ApiPageQuery.Build("/api/customers", page, pageSize, ("search", search), ("isActive", isActive), ("sortBy", sortBy), ("sortDescending", sortDescending)), zoneId, ct);
    }

    [HttpPost("/zone/customers/import"), ValidateAntiForgeryToken, RequestSizeLimit(5_500_000)]
    public async Task<IActionResult> ImportCustomers(IFormFile file, int? zoneId, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            TempData["CustomerImportSummary"] = "Choose a CSV file before importing.";
        else
        {
            var result = await api.PostFileAsync("/api/imports/customers/preview", file, ct);
            if (result is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty("jobId", out var job) && Guid.TryParse(job.GetString(), out var jobId) &&
                value.TryGetProperty("validCount", out var valid) && value.TryGetProperty("invalidCount", out var invalid))
            {
                TempData["CustomerImportJobId"] = jobId.ToString("D");
                TempData["CustomerImportSummary"] = $"Preview ready: {valid.GetInt32()} valid, {invalid.GetInt32()} invalid. Review and confirm to import the valid rows.";
                var previewErrors = value.TryGetProperty("rows", out var rows) && rows.ValueKind == JsonValueKind.Array
                    ? rows.EnumerateArray().Where(row => row.TryGetProperty("valid", out var isValid) && isValid.ValueKind == JsonValueKind.False)
                        .Select(row => $"Row {row.GetProperty("row").GetInt32()}: {row.GetProperty("error").GetString()}").ToArray()
                    : [];
                HttpContext.Session.SetString($"import-preview-errors:{jobId:N}", System.Text.Json.JsonSerializer.Serialize(previewErrors));
            }
            else TempData["CustomerImportSummary"] = "Import preview could not be created. Check the CSV format and API availability.";
        }
        return Redirect(zoneId.HasValue ? $"/zone/users?zoneId={zoneId.Value}" : "/zone/users");
    }

    [HttpPost("/zone/customers/import/confirm"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmCustomerImport(Guid jobId, int? zoneId, CancellationToken ct)
    {
        var result = await api.PostJsonAsync<JsonElement>($"/api/imports/customers/{jobId:D}/commit", new { }, ct);
        HttpContext.Session.Remove($"import-preview-errors:{jobId:N}");
        if (result is { ValueKind: JsonValueKind.Object } value &&
            value.TryGetProperty("importedCount", out var imported) && value.TryGetProperty("failedCount", out var failed))
            TempData["CustomerImportSummary"] = $"Import complete: {imported.GetInt32()} imported, {failed.GetInt32()} failed. Details are recorded in the import audit.";
        else TempData["CustomerImportSummary"] = "Import could not be committed. The preview may have expired; upload the file again.";
        return Redirect(zoneId.HasValue ? $"/zone/users?zoneId={zoneId.Value}" : "/zone/users");
    }

    [Route("/zone/reports")]
    public Task<IActionResult> Reports(int? zoneId, string period = "month", DateOnly? startDate = null, DateOnly? endDate = null, int? meterId = null, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(
            DateTime.UtcNow.AddHours(5).AddMinutes(30));
        var previousMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        var start = startDate ?? (period.ToLowerInvariant() switch
        {
            "day" => today,
            "week" => today.AddDays(-6),
            "year" => new DateOnly(today.Year, 1, 1),
            _ => previousMonth
        });
        var end = endDate ?? (period.ToLowerInvariant() switch
        {
            "day" => start,
            "week" => start.AddDays(6),
            "year" => new DateOnly(start.Year, 12, 31),
            _ => new DateOnly(start.Year, start.Month, DateTime.DaysInMonth(start.Year, start.Month))
        });
        ViewData["ReportStartDate"] = start.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        ViewData["ReportEndDate"] = end.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var path = ApiPageQuery.Build("/api/reports/consumption", 1, 1,
            ("period", period), ("startDate", start), ("endDate", end), ("meterId", meterId));
        return ApiPage("Reports & Analytics", "Zone consumption analysis", path, zoneId, ct);
    }

    [Route("/zone/alerts")]
    public async Task<IActionResult> Alerts(int? zoneId, int page = 1, int pageSize = 25, string? search = null, string? status = null,
        string? severity = null, string? sortBy = null, bool sortDescending = true, CancellationToken ct = default)
    {
        ViewData["Role"] = "zone";
        ViewData["Title"] = "High-Consumption Alerts";
        ViewBag.Meters = await api.GetAsync("/api/meters?page=1&pageSize=100", ct);
        ViewBag.Alerts = await api.GetAsync(ApiPageQuery.Build("/api/alerts", page, pageSize,
            ("search", search), ("status", status), ("severity", severity), ("sortBy", sortBy), ("sortDescending", sortDescending)), ct);
        return View("~/Views/Zone/Alerts.cshtml");
    }

    [HttpPost("/zone/alerts/evaluate"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EvaluateAlert(int meterId, DateTimeOffset periodStart, DateTimeOffset periodEnd, CancellationToken ct)
    {
        var result = await api.WriteJsonAsync(HttpMethod.Post, "/api/alerts/evaluate",
            System.Text.Json.JsonSerializer.SerializeToElement(new { meterId, periodStart, periodEnd }), ct);
        TempData["AlertMessage"] = result.Succeeded ? "Alert evaluation completed." : result.Error ?? "Alert evaluation failed.";
        return Redirect("/zone/alerts");
    }

    [Route("/zone/billing")]
    public async Task<IActionResult> Billing(CancellationToken ct)
    {
        ViewData["Role"] = "zone";
        ViewData["Title"] = "Billing Management";
        var meters = await api.GetAsync("/api/meters?page=1&pageSize=100", ct);
        var bills = await api.GetAsync("/api/bills/zone", ct);
        ViewBag.Meters = meters;
        ViewBag.Bills = bills;
        return View("~/Views/Zone/Billing.cshtml");
    }

    [HttpPost("/zone/billing/generate"), ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateBill(int meterId, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct)
    {
        // /api/billing/generate (BillingService) takes calendar dates; it records opening/closing readings and tariff.
        var result = await api.WriteJsonAsync(HttpMethod.Post, "/api/billing/generate",
            System.Text.Json.JsonSerializer.SerializeToElement(new { meterId, periodStart, periodEnd }), ct);
        TempData["BillingMessage"] = result.Succeeded ? "Bill generated successfully." : result.Error ?? "Bill generation failed.";
        return Redirect("/zone/billing");
    }

    [Route("/zone/commands")]
    public async Task<IActionResult> Commands(Guid? requestId, string? search, CancellationToken ct)
    {
        ViewData["Role"] = "zone";
        ViewData["Title"] = "Bulk Meter Commands";
        var meters = await api.GetAsync("/api/meters?page=1&pageSize=100", ct);
        ViewBag.Meters = meters;
        ViewBag.RequestId = requestId;
        JsonElement? request = null;
        ViewBag.IsInitialCommandRequest = false;
        if (requestId.HasValue)
        {
            var initialRequestKey = $"initial-command-request:{requestId.Value:N}";
            var initialRequestJson = HttpContext.Session.GetString(initialRequestKey);
            if (initialRequestJson is not null)
            {
                HttpContext.Session.Remove(initialRequestKey);
                using var document = JsonDocument.Parse(initialRequestJson);
                var initialRequest = document.RootElement;
                if (initialRequest.TryGetProperty("id", out var initialRequestId) &&
                    initialRequestId.GetGuid() == requestId.Value)
                {
                    request = initialRequest.Clone();
                    ViewBag.IsInitialCommandRequest = true;
                }
            }

            if (request is null)
                request = await api.GetAsync($"/api/meter-commands/{requestId:D}", ct);
        }
        ViewBag.Request = request;
        return View("~/Views/Zone/Commands.cshtml");
    }

    [HttpPost("/zone/commands"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitCommands(int[] meterIds, string commandType, CancellationToken ct)
    {
        if (meterIds is null || meterIds.Length == 0)
        {
            TempData["CommandMessage"] = "Select at least one meter.";
            return Redirect("/zone/commands");
        }
        var type = commandType == "RequestLatestReading" ? "RequestLatestReading" : "PingMeter";
        var result = await api.WriteJsonAsync(HttpMethod.Post, "/api/meter-commands/bulk",
            System.Text.Json.JsonSerializer.SerializeToElement(new { meterIds, commandType = type }), ct);
        if (result.Succeeded && result.Body is JsonElement body && body.TryGetProperty("id", out var id))
        {
            var requestId = id.GetGuid();
            TempData["CommandMessage"] = $"Bulk request created: {requestId:D}";
            HttpContext.Session.SetString($"initial-command-request:{requestId:N}", body.GetRawText());
            return Redirect($"/zone/commands?requestId={requestId:D}");
        }
        TempData["CommandMessage"] = result.Error ?? "Bulk command request failed.";
        return Redirect("/zone/commands");
    }

    [Route("/zone/notifications")]
    public Task<IActionResult> Notifications(int? zoneId, int page = 1, int pageSize = 25, string? search = null, bool? isRead = null,
        string? sortBy = null, bool sortDescending = true, CancellationToken ct = default) =>
        ApiPage("Notifications", "Zone notifications", ApiPageQuery.Build("/api/notifications", page, pageSize,
            ("search", search), ("isRead", isRead), ("sortBy", sortBy), ("sortDescending", sortDescending)), zoneId, ct);

    [Route("/zone/settings")]
    public Task<IActionResult> Settings(int? zoneId, CancellationToken ct) =>
        ApiPage("Settings", "Zone thresholds and notification channels", "/api/settings/zone", zoneId, ct);

    private async Task<IActionResult> ApiPage(string title, string subtitle, string path, int? zoneId, CancellationToken ct)
    {
        var zonesResponse = await api.GetAsync(ZonesApiPath, ct);
        var zones = ParseZones(zonesResponse);
        var assignedZoneId = int.TryParse(User.FindFirst("zone_id")?.Value, out var assignedId) ? assignedId : (int?)null;
        var selectedZone = assignedZoneId is int scopedZoneId
            ? zones.FirstOrDefault(zone => zone.Id == scopedZoneId)
            : null;
        var zoneUnavailable = zonesResponse is null;
        JsonElement? data = null;
        string? errorMessage = zoneUnavailable ? "Could not load zones from the Backend API." : null;

        if (zoneId.HasValue && selectedZone is null && !zoneUnavailable)
            errorMessage = "The selected zone is not available. Choose a zone from the selector.";
        else if (selectedZone is not null)
        {
            var zoneScopedPath = $"{path}{(path.Contains('?') ? "&" : "?")}zoneId={selectedZone.Id}";
            if (path.StartsWith("/api/meters/", StringComparison.Ordinal))
            {
                var meters = await api.GetAsync($"/api/meters?zoneId={selectedZone.Id}&page=1&pageSize=100", ct);
                var meterId = int.Parse(path["/api/meters/".Length..], System.Globalization.CultureInfo.InvariantCulture);
                if (!ContainsRecordId(meters, meterId))
                    errorMessage = "That meter does not belong to the selected zone.";
                else
                    data = await api.GetAsync(path, ct);
            }
            else
            {
                data = await api.GetAsync(zoneScopedPath, ct);
            }

            if (data is null && errorMessage is null)
                errorMessage = "The selected zone data could not be loaded from the Backend API.";
        }

        ViewData["Role"] = "zone";
        ViewData["SelectedZoneId"] = selectedZone?.Id;
        return View("~/Views/Shared/ContentPage.cshtml", new PageViewModel
        {
            Title = title,
            Subtitle = subtitle,
            ApiPath = selectedZone is null ? null : $"{path}?zoneId={selectedZone.Id}",
            Data = data,
            ErrorMessage = errorMessage,
            Zones = zones,
            SelectedZoneId = selectedZone?.Id,
            ZoneSelectionRequired = selectedZone is null && errorMessage is null,
            EnableCustomerImport = title == "User Management",
            EnableMeterImport = title == "Meter Management",
            CustomerImportJobId = ViewData["CustomerImportJobId"] as Guid?,
            CustomerImportErrors = ViewData["CustomerImportErrors"] as IReadOnlyList<string> ?? [],
            MeterImportJobId = ViewData["MeterImportJobId"] as Guid?,
            MeterImportErrors = ViewData["MeterImportErrors"] as IReadOnlyList<string> ?? []
        });
    }

    private static IReadOnlyList<ZoneOptionViewModel> ParseZones(JsonElement? response)
    {
        if (response is not { ValueKind: JsonValueKind.Object } value ||
            !TryGetProperty(value, "items", out var items) ||
            items.ValueKind != JsonValueKind.Array)
            return [];

        return items.EnumerateArray()
            .Where(item => TryGetProperty(item, "id", out _) && TryGetProperty(item, "name", out _))
            .Select(item =>
            {
                TryGetProperty(item, "id", out var id);
                TryGetProperty(item, "name", out var name);
                return new ZoneOptionViewModel(id.GetInt32(), name.GetString() ?? string.Empty);
            })
            .ToArray();
    }

    private static bool TryGetProperty(JsonElement element, string propertyName, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static bool ContainsRecordId(JsonElement? response, int id)
    {
        if (response is not { ValueKind: JsonValueKind.Object } value ||
            !TryGetProperty(value, "items", out var items) ||
            items.ValueKind != JsonValueKind.Array)
            return false;

        return items.EnumerateArray().Any(item =>
            TryGetProperty(item, "id", out var recordId) &&
            recordId.ValueKind == JsonValueKind.Number &&
            recordId.GetInt32() == id);
    }
}

 [Authorize(Roles = "Enterprise Admin")]
public sealed class EnterpriseController(MdmsApiClient api) : Controller
{
    [Route("/enterprise/dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct) => await ApiPage("Dashboard", "Organisation-wide overview", "/api/dashboard/enterprise", ct);
    [Route("/enterprise/zones")]
    public async Task<IActionResult> Zones(int page = 1, int pageSize = 25, string? search = null, bool? isActive = null,
        string? sortBy = null, bool sortDescending = false, CancellationToken ct = default) =>
        await ApiPage("Zone Management", "Organisation zones", ApiPageQuery.Build("/api/zones", page, pageSize,
            ("search", search), ("isActive", isActive), ("sortBy", sortBy), ("sortDescending", sortDescending)), ct);
    [Route("/enterprise/map")]
    public async Task<IActionResult> Map(CancellationToken ct)
    {
        var result = await ApiPage("Enterprise map", "Zone locations and current operational indicators", "/api/reports/map", ct);
        if (result is ViewResult view && view.Model is PageViewModel model) model.EnableZoneMap = true;
        return result;
    }
    [Route("/enterprise/zones/{id}")]
    public async Task<IActionResult> ZoneDetails(string id, CancellationToken ct)
    {
        var result = await ApiPage("Zone Details", $"Zone {id}", $"/api/zones/{Uri.EscapeDataString(id)}", ct);
        if (result is ViewResult view && view.Model is PageViewModel model && int.TryParse(id, out var zoneId))
        {
            model.EnableZoneAdminProvisioning = true;
            model.SelectedZoneId = zoneId;
            ViewData["ZoneAdminProvisionMessage"] = TempData["ZoneAdminProvisionMessage"];
        }
        return result;
    }
    [Route("/enterprise/meters")]
    public async Task<IActionResult> Meters(int page = 1, int pageSize = 25, string? search = null, string? status = null,
        string? sortBy = null, bool sortDescending = false, CancellationToken ct = default) =>
        await ApiPage("Meter Management", "Meters across all zones", ApiPageQuery.Build("/api/meters", page, pageSize,
            ("search", search), ("status", status), ("sortBy", sortBy), ("sortDescending", sortDescending)), ct);
    [Route("/enterprise/users")]
    public async Task<IActionResult> Users(int page = 1, int pageSize = 25, string? search = null, string? role = null, bool? isActive = null,
        int? zoneId = null, string? sortBy = null, bool sortDescending = false, CancellationToken ct = default) =>
        await ApiPage("User & Role Management", "Administrator and end-user accounts", ApiPageQuery.Build("/api/users", page, pageSize,
            ("search", search), ("role", role), ("isActive", isActive), ("zoneId", zoneId), ("sortBy", sortBy), ("sortDescending", sortDescending)), ct);
    [Route("/enterprise/reports")]
    public async Task<IActionResult> Reports(string period = "month", DateOnly? startDate = null, DateOnly? endDate = null,
        int? zoneId = null, int? meterId = null, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var previousMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        var start = startDate ?? (period.ToLowerInvariant() switch
        {
            "day" => today, "week" => today.AddDays(-6), "year" => new DateOnly(today.Year, 1, 1), _ => previousMonth
        });
        var end = endDate ?? (period.ToLowerInvariant() switch
        {
            "day" => start, "week" => start.AddDays(6), "year" => new DateOnly(start.Year, 12, 31), _ => new DateOnly(start.Year, start.Month, DateTime.DaysInMonth(start.Year, start.Month))
        });
        ViewData["ReportStartDate"] = start.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        ViewData["ReportEndDate"] = end.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var path = ApiPageQuery.Build("/api/reports/consumption", 1, 1,
            ("period", period), ("startDate", start), ("endDate", end), ("zoneId", zoneId), ("meterId", meterId));
        return await ApiPage("Reports & Analytics", "Consumption trends from stored meter readings", path, ct);
    }
    [Route("/enterprise/alerts")]
    public async Task<IActionResult> Alerts(int page = 1, int pageSize = 25, string? search = null, string? status = null,
        string? severity = null, int? zoneId = null, string? sortBy = null, bool sortDescending = true, CancellationToken ct = default) =>
        await ApiPage("Alerts", "Organisation alerts", ApiPageQuery.Build("/api/alerts", page, pageSize,
            ("search", search), ("status", status), ("severity", severity), ("zoneId", zoneId), ("sortBy", sortBy), ("sortDescending", sortDescending)), ct);
    [Route("/enterprise/notifications")]
    public async Task<IActionResult> Notifications(int page = 1, int pageSize = 25, string? search = null, bool? isRead = null,
        string? sortBy = null, bool sortDescending = true, CancellationToken ct = default) =>
        await ApiPage("Notifications", "Organisation notifications", ApiPageQuery.Build("/api/notifications", page, pageSize,
            ("search", search), ("isRead", isRead), ("sortBy", sortBy), ("sortDescending", sortDescending)), ct);
    [Route("/enterprise/audit")]
    public async Task<IActionResult> Audit(int page = 1, int pageSize = 25, string? search = null, string? entityType = null, string? actor = null,
        string? action = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? sortBy = null, bool sortDescending = true, CancellationToken ct = default) =>
        await ApiPage("Audit Logs", "Recorded system activity", ApiPageQuery.Build("/api/audit-logs", page, pageSize,
            ("search", search), ("entityType", entityType), ("actor", actor), ("action", action), ("from", from), ("to", to), ("sortBy", sortBy), ("sortDescending", sortDescending)), ct);
    [Route("/enterprise/settings")]
    public async Task<IActionResult> Settings(CancellationToken ct) => await ApiPage("Settings & Configuration", "Enterprise policies", "/api/settings/enterprise", ct);

    private async Task<IActionResult> ApiPage(string title, string subtitle, string path, CancellationToken ct)
    {
        var data = await api.GetAsync(path, ct);
        ViewData["Role"] = "enterprise";
        return View("~/Views/Shared/ContentPage.cshtml", new PageViewModel
        {
            Title = title, Subtitle = subtitle, ApiPath = path, Data = data,
            ErrorMessage = data is null ? "The Backend API is unavailable or returned no data." : null
        });
    }
}
