using MDMS.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MDMS.Infrastructure.Identity;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for system settings and customer preferences.</summary>
[Route("api/settings")]
public sealed class SettingsController(IReadService service, IManagementService management) : ApiControllerBase(service)
{
    /// <summary>Lists system settings.</summary>
    [HttpGet]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    [ProducesResponseType(typeof(ZoneSettingResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SettingResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await ReadService.GetSettingsAsync(cancellationToken));

    /// <summary>Gets zone settings for a selected zone.</summary>
    [HttpGet("zone")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    [ProducesResponseType(typeof(IReadOnlyList<SettingResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ZoneSettingResponse>> GetZone(int? zoneId, CancellationToken cancellationToken)
    {
        if (IsZoneAdmin && zoneId is null) zoneId = ZoneScopeId;
        var result = await ReadService.GetZoneSettingsAsync(zoneId ?? 1, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Gets enterprise settings.</summary>
    [HttpGet("enterprise")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    [ProducesResponseType(typeof(IReadOnlyList<SettingResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<EnterpriseSettingResponse>> GetEnterprise(CancellationToken cancellationToken)
    {
        var result = await ReadService.GetEnterpriseSettingsAsync(cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("profile")]
    [ProducesResponseType(typeof(ProfileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        return ToActionResult(await management.GetProfileAsync(userId, cancellationToken));
    }

    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile(ProfileWriteRequest request, CancellationToken cancellationToken)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        return ToActionResult(await management.UpdateProfileAsync(userId, request, User.Identity?.Name ?? userId.ToString(), cancellationToken));
    }

    [HttpPut("preferences")]
    public async Task<IActionResult> UpdatePreferences(NotificationPreferencesWriteRequest request, CancellationToken cancellationToken)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        return ToActionResult(await management.UpdateNotificationPreferencesAsync(userId, request, cancellationToken));
    }

    [HttpPut("zone")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
    public async Task<IActionResult> UpdateZone(ZoneSettingsWriteRequest request, int? zoneId, CancellationToken cancellationToken)
    {
        if (IsZoneAdmin && zoneId is null) zoneId = ZoneScopeId;
        if (zoneId is not int id) return BadRequest(new { error = "zoneId is required for enterprise administrators." });
        return ToActionResult(await management.UpdateZoneSettingsAsync(id, request, User.Identity?.Name ?? "unknown", cancellationToken));
    }

    [HttpPut("enterprise")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    public async Task<IActionResult> UpdateEnterprise(EnterpriseSettingsWriteRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await management.UpdateEnterpriseSettingsAsync(request, User.Identity?.Name ?? "unknown", cancellationToken));

    private IActionResult ToActionResult<T>(ServiceResult<T> result)
    {
        if (result.NotFound) return NotFound();
        if (result.Forbidden) return Forbid();
        if (result.Conflict) return Conflict(new { error = result.Error });
        return result.Succeeded ? Ok(result.Value) : BadRequest(new { error = result.Error });
    }
}

/// <summary>Read endpoints for customer preferences.</summary>
[ApiController]
[Authorize(Roles = MdmsRoles.All)]
[Route("api/preferences")]
[Produces("application/json")]
public sealed class PreferencesController(IReadService service) : ControllerBase
{
    /// <summary>Lists preferences, optionally filtered by customer.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PageResponse<PreferenceResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<PreferenceResponse>>> GetAll(int page = 1, int pageSize = 25, int? customerId = null, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = ApiControllerBase.NormalizePaging(page, pageSize);
        if (User.IsInRole(MdmsRoles.EndUser))
        {
            if (!int.TryParse(User.FindFirst("customer_id")?.Value, out var scopeId)) return Forbid();
            customerId = scopeId;
        }
        return Ok(await service.GetPreferencesAsync(page, pageSize, customerId, cancellationToken));
    }
}
