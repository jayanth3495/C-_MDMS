using System.Reflection;
using System.Security.Claims;
using MDMS.API.Controllers;
using MDMS.Application;
using MDMS.Domain;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.Tests;

public sealed class UnifiedNotificationsTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static IReadOnlyList<NotificationResponse> SampleNotifications() =>
    [
        new(1, 1, "Monthly bill available", "Your December electricity statement is ready.", NotificationType.Bill, BaseTime.AddHours(1), IsRead: false),
        new(2, 1, "Scheduled maintenance", "Grid maintenance is scheduled for Sunday.", NotificationType.System, BaseTime.AddHours(2), IsRead: true),
        new(1, 1, "Monthly bill available", "Your December electricity statement is ready.", NotificationType.Bill, BaseTime.AddHours(1), IsRead: false) // duplicate id
    ];

    private static IReadOnlyList<AlertResponse> SampleAlerts() =>
    [
        new(10, 5, "MDM-000001", "High consumption detected", "Recorded 260.00 kWh for 01 Nov 2026 to 30 Nov 2026; threshold 200.00 kWh.", AlertSeverity.High, AlertStatus.Open, BaseTime.AddHours(3))
        {
            Type = AlertType.HighConsumption,
            CustomerId = 1,
            ZoneId = 1,
            ConsumptionKwh = 260m,
            ThresholdKwh = 200m,
            PeriodStart = new DateOnly(2026, 11, 1),
            PeriodEnd = new DateOnly(2026, 11, 30)
        },
        new(11, 6, "MDM-000002", "High consumption detected", "Recorded 225.00 kWh for 01 Oct 2026 to 31 Oct 2026; threshold 200.00 kWh.", AlertSeverity.High, AlertStatus.Acknowledged, BaseTime.AddHours(4))
        {
            Type = AlertType.HighConsumption,
            CustomerId = 1,
            ZoneId = 1,
            ConsumptionKwh = 225m,
            ThresholdKwh = 200m,
            PeriodStart = new DateOnly(2026, 10, 1),
            PeriodEnd = new DateOnly(2026, 10, 31)
        },
        new(12, 6, "MDM-000002", "Meter communication interruption", "Should be excluded because type is General.", AlertSeverity.High, AlertStatus.Open, BaseTime.AddHours(5))
        {
            Type = AlertType.General,
            CustomerId = 1,
            ZoneId = 1
        }
    ];

    [Fact]
    public void Build_CombinesBillSystemAndHighConsumptionWithoutDuplicates()
    {
        var result = UnifiedNotificationBuilder.Build(
            SampleNotifications(),
            SampleAlerts(),
            page: 1,
            pageSize: 25);

        Assert.Equal(4, result.TotalCount);
        Assert.Equal(4, result.Summary.TotalCount);
        Assert.Equal(2, result.Summary.HighConsumptionAlertCount);
        Assert.Equal(2, result.Summary.UnreadCount);

        Assert.Equal(4, result.Items.Select(x => x.ItemKey).Distinct().Count());
        Assert.Contains(result.Items, x => x.Category == "Bill" && x.Title == "Monthly bill available" && !x.IsRead && x.CanMarkAsRead);
        Assert.Contains(result.Items, x => x.Category == "System" && x.Title == "Scheduled maintenance" && x.IsRead && !x.CanMarkAsRead);

        var openHighConsumption = Assert.Single(result.Items, x => x.Category == "HighConsumption" && x.SourceId == 10);
        Assert.Equal("MDM-000001", openHighConsumption.MeterNumber);
        Assert.Equal(260m, openHighConsumption.ConsumptionKwh);
        Assert.Equal(200m, openHighConsumption.ThresholdKwh);
        Assert.Equal(new DateOnly(2026, 11, 1), openHighConsumption.PeriodStart);
        Assert.Equal(new DateOnly(2026, 11, 30), openHighConsumption.PeriodEnd);
        Assert.False(openHighConsumption.IsRead);
        Assert.False(openHighConsumption.CanMarkAsRead);
        Assert.Equal(AlertStatus.Open, openHighConsumption.AlertStatus);
    }

    [Theory]
    [InlineData("HighConsumption", 2)]
    [InlineData("High Consumption", 2)]
    [InlineData("Bill", 1)]
    [InlineData("System", 1)]
    [InlineData("All", 4)]
    public void Build_FiltersByTypeWhilePreservingSummaryCounts(string typeFilter, int expectedFilteredCount)
    {
        var result = UnifiedNotificationBuilder.Build(
            SampleNotifications(),
            SampleAlerts(),
            page: 1,
            pageSize: 25,
            type: typeFilter);

        Assert.Equal(expectedFilteredCount, result.TotalCount);
        Assert.Equal(expectedFilteredCount, result.Items.Count);
        Assert.Equal(4, result.Summary.TotalCount);
        Assert.Equal(2, result.Summary.HighConsumptionAlertCount);
        Assert.Equal(2, result.Summary.UnreadCount);
    }

    [Fact]
    public void Build_StripsDemoNotificationPrefixWithoutAlteringRestOfMessage()
    {
        var notifications = new[]
        {
            new NotificationResponse(
                50,
                1,
                "Sample high consumption alert",
                "Demo notification: Your electricity consumption is higher than the usual level. Please review your meter consumption details.",
                NotificationType.Alert,
                BaseTime,
                IsRead: true),
            new NotificationResponse(
                51,
                1,
                "Monthly bill available",
                "Your latest electricity statement is available in your account.",
                NotificationType.Bill,
                BaseTime,
                IsRead: true)
        };

        var result = UnifiedNotificationBuilder.Build(notifications, [], page: 1, pageSize: 25);

        var alertNotif = Assert.Single(result.Items, x => x.SourceId == 50);
        Assert.Equal("Alert", alertNotif.Category);
        Assert.Equal("Your electricity consumption is higher than the usual level. Please review your meter consumption details.", alertNotif.Message);
        Assert.Null(alertNotif.MeterNumber);
        Assert.Null(alertNotif.ConsumptionKwh);
        Assert.Null(alertNotif.ThresholdKwh);
        Assert.Null(alertNotif.PeriodStart);
        Assert.Null(alertNotif.PeriodEnd);

        var billNotif = Assert.Single(result.Items, x => x.SourceId == 51);
        Assert.Equal("Your latest electricity statement is available in your account.", billNotif.Message);

        // Filtering by HighConsumption also includes NotificationType.Alert records
        var filtered = UnifiedNotificationBuilder.Build(notifications, [], page: 1, pageSize: 25, type: "HighConsumption");
        Assert.Single(filtered.Items);
        Assert.Equal(50, filtered.Items[0].SourceId);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    [InlineData(null, 4)]
    public void Build_FiltersByReadStatus(bool? isRead, int expectedCount)
    {
        var result = UnifiedNotificationBuilder.Build(
            SampleNotifications(),
            SampleAlerts(),
            page: 1,
            pageSize: 25,
            isRead: isRead);

        Assert.Equal(expectedCount, result.TotalCount);
        if (isRead.HasValue)
            Assert.All(result.Items, x => Assert.Equal(isRead.Value, x.IsRead));
    }

    [Theory]
    [InlineData("MDM-000001", 1)]
    [InlineData("december", 1)]
    [InlineData("maintenance", 1)]
    [InlineData("260.00", 1)]
    public void Build_SearchesAcrossTitleMessageAndMeterNumber(string search, int expectedCount)
    {
        var result = UnifiedNotificationBuilder.Build(
            SampleNotifications(),
            SampleAlerts(),
            page: 1,
            pageSize: 25,
            search: search);

        Assert.Equal(expectedCount, result.TotalCount);
    }

    [Fact]
    public void Build_SupportsSortingAndPagination()
    {
        var page1 = UnifiedNotificationBuilder.Build(
            SampleNotifications(),
            SampleAlerts(),
            page: 1,
            pageSize: 2,
            sortBy: "createdAt",
            sortDescending: true);

        var page2 = UnifiedNotificationBuilder.Build(
            SampleNotifications(),
            SampleAlerts(),
            page: 2,
            pageSize: 2,
            sortBy: "createdAt",
            sortDescending: true);

        Assert.Equal(4, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(2, page2.Items.Count);
        Assert.Equal(11, page1.Items[0].SourceId);
        Assert.Equal(10, page1.Items[1].SourceId);
        Assert.Equal(2, page2.Items[0].SourceId);
        Assert.Equal(1, page2.Items[1].SourceId);

        // Sorting by remaining columns works; removed column sort keys fall back to createdAt
        var byTitleAsc = UnifiedNotificationBuilder.Build(
            SampleNotifications(),
            SampleAlerts(),
            page: 1,
            pageSize: 10,
            sortBy: "title",
            sortDescending: false);
        Assert.Equal("High consumption detected", byTitleAsc.Items[0].Title);

        var removedSortFallback = UnifiedNotificationBuilder.Build(
            SampleNotifications(),
            SampleAlerts(),
            page: 1,
            pageSize: 2,
            sortBy: "meterNumber",
            sortDescending: true);
        Assert.Equal(11, removedSortFallback.Items[0].SourceId);
    }

    [Fact]
    public async Task NotificationsController_GetUnified_UsesCustomerClaimAndRestrictsToEndUser()
    {
        var authorize = typeof(NotificationsController)
            .GetMethod(nameof(NotificationsController.GetUnified))!
            .GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorize);
        Assert.Equal(MdmsRoles.EndUser, authorize!.Roles);

        // Ensure client cannot supply a customerId parameter on GetUnified
        var parameters = typeof(NotificationsController)
            .GetMethod(nameof(NotificationsController.GetUnified))!
            .GetParameters();
        Assert.DoesNotContain(parameters, p => string.Equals(p.Name, "customerId", StringComparison.OrdinalIgnoreCase));

        var readService = DispatchProxy.Create<IReadService, RecordingUnifiedReadProxy>();
        var proxy = (RecordingUnifiedReadProxy)(object)readService;
        var controller = CreateNotificationsController(readService, management: null!, MdmsRoles.EndUser, ("customer_id", "77"));

        var actionResult = await controller.GetUnified(page: 2, pageSize: 10, type: "Bill", isRead: false, search: "statement");

        Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(77, proxy.CustomerId);
        Assert.Equal(2, proxy.Page);
        Assert.Equal(10, proxy.PageSize);
        Assert.Equal("Bill", proxy.Type);
        Assert.False(proxy.IsRead);
        Assert.Equal("statement", proxy.Search);
    }

    [Fact]
    public async Task NotificationsController_GetUnified_WithoutCustomerClaim_ReturnsForbid()
    {
        var readService = DispatchProxy.Create<IReadService, RecordingUnifiedReadProxy>();
        var controller = CreateNotificationsController(readService, management: null!, MdmsRoles.EndUser);

        var actionResult = await controller.GetUnified();

        Assert.IsType<ForbidResult>(actionResult.Result);
    }

    [Fact]
    public async Task NotificationsController_SetReadState_PassesAuthenticatedCustomerScope()
    {
        var readService = DispatchProxy.Create<IReadService, RecordingUnifiedReadProxy>();
        var management = DispatchProxy.Create<IManagementService, RecordingManagementProxy>();
        var mgmtProxy = (RecordingManagementProxy)(object)management;
        var controller = CreateNotificationsController(readService, management, MdmsRoles.EndUser, ("customer_id", "19"));

        var result = await controller.SetReadState(55, new NotificationReadRequest(true), CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
        Assert.Equal(55, mgmtProxy.NotificationId);
        Assert.True(mgmtProxy.IsRead);
        Assert.Equal(19, mgmtProxy.CustomerId);
    }

    private static NotificationsController CreateNotificationsController(
        IReadService readService,
        IManagementService management,
        string role,
        params (string Name, string Value)[] claims)
    {
        var identityClaims = claims.Select(c => new Claim(c.Name, c.Value))
            .Append(new Claim(ClaimTypes.Role, role));
        return new NotificationsController(readService, management)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(identityClaims, "unit-test"))
                }
            }
        };
    }

    public class RecordingUnifiedReadProxy : DispatchProxy
    {
        public int CustomerId { get; private set; }
        public int Page { get; private set; }
        public int PageSize { get; private set; }
        public string? Type { get; private set; }
        public bool? IsRead { get; private set; }
        public string? Search { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(IReadService.GetUnifiedNotificationsAsync) || args is null)
                throw new NotSupportedException($"Unexpected read-service call: {targetMethod?.Name}.");

            CustomerId = (int)args[0]!;
            Page = (int)args[1]!;
            PageSize = (int)args[2]!;
            Type = (string?)args[4];
            IsRead = (bool?)args[5];
            Search = (string?)args[6];
            return Task.FromResult(new UnifiedNotificationsResponse([], Page, PageSize, 0, new UnifiedNotificationSummary(0, 0, 0)));
        }
    }

    public class RecordingManagementProxy : DispatchProxy
    {
        public int NotificationId { get; private set; }
        public bool IsRead { get; private set; }
        public int? CustomerId { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(IManagementService.SetNotificationReadAsync) || args is null)
                throw new NotSupportedException($"Unexpected management call: {targetMethod?.Name}.");

            NotificationId = (int)args[0]!;
            IsRead = (bool)args[1]!;
            CustomerId = (int?)args[2];
            return Task.FromResult(new ServiceResult<bool>(false, "Outside customer scope"));
        }
    }
}
