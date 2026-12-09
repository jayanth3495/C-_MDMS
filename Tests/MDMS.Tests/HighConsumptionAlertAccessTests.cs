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

public sealed class HighConsumptionAlertAccessTests
{
    [Fact]
    public async Task EndUserAlertQuery_UsesCustomerClaimAndIgnoresRequestedZone()
    {
        var service = CreateReadServiceProxy();
        var controller = CreateController(service, MdmsRoles.EndUser, ("customer_id", "42"));

        await controller.GetAll(page: 1, pageSize: 25, zoneId: 99, type: AlertType.HighConsumption);

        Assert.Equal(42, service.CustomerId);
        Assert.Null(service.ZoneId);
        Assert.Equal(AlertType.HighConsumption, service.Type);
    }

    [Fact]
    public async Task ZoneAdminAlertQuery_UsesAssignedZoneClaim()
    {
        var service = CreateReadServiceProxy();
        var controller = CreateController(service, MdmsRoles.ZoneAdmin, ("zone_id", "17"));

        await controller.GetAll(page: 1, pageSize: 25, zoneId: 99);

        Assert.Equal(17, service.ZoneId);
        Assert.Null(service.CustomerId);
    }

    [Fact]
    public async Task EnterpriseAdminAlertQuery_CanViewOrganisationWideAlerts()
    {
        var service = CreateReadServiceProxy();
        var controller = CreateController(service, MdmsRoles.EnterpriseAdmin);

        await controller.GetAll(page: 1, pageSize: 25);

        Assert.Null(service.ZoneId);
        Assert.Null(service.CustomerId);
    }

    [Fact]
    public void AlertsController_RestrictsAccessToKnownRoles()
    {
        var authorize = typeof(AlertsController).GetMethod(nameof(AlertsController.GetAll))!
            .GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorize);

        Assert.Equal(MdmsRoles.All, authorize!.Roles);
        Assert.Contains(MdmsRoles.EndUser, authorize.Roles!.Split(','));
        Assert.Contains(MdmsRoles.ZoneAdmin, authorize.Roles.Split(','));
        Assert.Contains(MdmsRoles.EnterpriseAdmin, authorize.Roles.Split(','));

        var evaluationAuthorize = typeof(AlertsController).GetMethod(nameof(AlertsController.EvaluateHighConsumption))!
            .GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal(MdmsRoles.All, evaluationAuthorize?.Roles);
    }

    private static RecordingReadServiceProxy CreateReadServiceProxy()
    {
        var service = DispatchProxy.Create<IReadService, RecordingReadServiceProxy>();
        return (RecordingReadServiceProxy)(object)service;
    }

    private static AlertsController CreateController(
        RecordingReadServiceProxy service,
        string role,
        params (string Name, string Value)[] claims)
    {
        var identityClaims = claims.Select(claim => new Claim(claim.Name, claim.Value))
            .Append(new Claim(ClaimTypes.Role, role));
        var controller = new AlertsController((IReadService)(object)service, highConsumptionAlerts: null!);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(identityClaims, "unit-test"))
            }
        };
        return controller;
    }

    public class RecordingReadServiceProxy : DispatchProxy
    {
        public int? CustomerId { get; private set; }
        public int? ZoneId { get; private set; }
        public AlertType? Type { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(IReadService.GetAlertsAsync) || args is null)
                throw new NotSupportedException($"Unexpected read-service call: {targetMethod?.Name}.");

            ZoneId = (int?)args[2];
            CustomerId = (int?)args[12];
            Type = (AlertType?)args[13];
            return Task.FromResult(new PageResponse<AlertResponse>([], 1, 25, 0));
        }
    }
}
