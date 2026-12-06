using MDMS.Application;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

/// <summary>Read-only role-specific dashboard summaries.</summary>
[Route("api/dashboards")]
public sealed class DashboardsController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Gets the End-user dashboard for a previewed customer.</summary>
    [HttpGet("/api/dashboard/end-user")]
    [ProducesResponseType(typeof(CustomerDashboardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerDashboardResponse>> GetEndUser(int? customerId, CancellationToken cancellationToken)
    {
        var id = customerId ?? 1;
        var result = await ReadService.GetCustomerDashboardAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Gets the Zone dashboard for a previewed zone.</summary>
    [HttpGet("/api/dashboard/zone")]
    [ProducesResponseType(typeof(ZoneDashboardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneDashboardResponse>> GetZone(int? zoneId, CancellationToken cancellationToken)
    {
        var id = zoneId ?? 1;
        var result = await ReadService.GetZoneDashboardAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Gets the Enterprise organisation dashboard.</summary>
    [HttpGet("/api/dashboard/enterprise")]
    [ProducesResponseType(typeof(AdminDashboardResponse), StatusCodes.Status200OK)]
    public Task<ActionResult<AdminDashboardResponse>> GetEnterprise(CancellationToken cancellationToken) =>
        GetAdmin(cancellationToken);

    /// <summary>Gets the system administrator dashboard.</summary>
    [HttpGet("admin")]
    [ProducesResponseType(typeof(AdminDashboardResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminDashboardResponse>> GetAdmin(CancellationToken cancellationToken) =>
        Ok(await ReadService.GetAdminDashboardAsync(cancellationToken));

    /// <summary>Gets a zone administrator dashboard.</summary>
    [HttpGet("zone-admin/{zoneId:int}")]
    [ProducesResponseType(typeof(ZoneDashboardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneDashboardResponse>> GetZoneAdmin(int zoneId, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetZoneDashboardAsync(zoneId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Gets a customer dashboard.</summary>
    [HttpGet("customer/{customerId:int}")]
    [ProducesResponseType(typeof(CustomerDashboardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerDashboardResponse>> GetCustomer(int customerId, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetCustomerDashboardAsync(customerId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}
