using MDMS.Application;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for system settings and customer preferences.</summary>
[Route("api/settings")]
public sealed class SettingsController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists system settings.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ZoneSettingResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SettingResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await ReadService.GetSettingsAsync(cancellationToken));

    /// <summary>Gets zone settings for a selected zone.</summary>
    [HttpGet("zone")]
    [ProducesResponseType(typeof(IReadOnlyList<SettingResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ZoneSettingResponse>> GetZone(int? zoneId, CancellationToken cancellationToken)
    {
        var result = await ReadService.GetZoneSettingsAsync(zoneId ?? 1, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Gets enterprise settings.</summary>
    [HttpGet("enterprise")]
    [ProducesResponseType(typeof(IReadOnlyList<SettingResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<EnterpriseSettingResponse>> GetEnterprise(CancellationToken cancellationToken)
    {
        var result = await ReadService.GetEnterpriseSettingsAsync(cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}

/// <summary>Read endpoints for customer preferences.</summary>
[ApiController]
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
        return Ok(await service.GetPreferencesAsync(page, pageSize, customerId, cancellationToken));
    }
}
