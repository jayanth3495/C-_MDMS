using MDMS.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MDMS.Infrastructure.Identity;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for customer notifications.</summary>
[Route("api/notifications")]
public sealed class NotificationsController(IReadService service, IManagementService management) : ApiControllerBase(service)
{
    /// <summary>Lists notifications with optional customer and read-state filters.</summary>
    [HttpGet]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(PageResponse<NotificationResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<NotificationResponse>>> GetAll(int page = 1, int pageSize = 25, int? customerId = null, int? zoneId = null, bool? isRead = null, string? search = null, string? sortBy = null, bool sortDescending = true, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        if (IsEndUser)
        {
            if (CustomerScopeId is not int scopeCustomerId) return Forbid();
            customerId = scopeCustomerId;
        }
        if (IsZoneAdmin && zoneId is null) zoneId = ZoneScopeId;
        return Ok(await ReadService.GetNotificationsAsync(page, pageSize, customerId, zoneId, isRead, cancellationToken, search, sortBy, sortDescending));
    }

    /// <summary>Lists unified notifications and high-consumption alerts for the authenticated End User.</summary>
    [HttpGet("unified")]
    [Authorize(Roles = MdmsRoles.EndUser)]
    [ProducesResponseType(typeof(UnifiedNotificationsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<UnifiedNotificationsResponse>> GetUnified(
        int page = 1,
        int pageSize = 25,
        string? type = null,
        bool? isRead = null,
        string? search = null,
        string? sortBy = null,
        bool sortDescending = true,
        CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        if (CustomerScopeId is not int scopeCustomerId) return Forbid();
        return Ok(await ReadService.GetUnifiedNotificationsAsync(
            scopeCustomerId,
            page,
            pageSize,
            cancellationToken,
            type,
            isRead,
            search,
            sortBy,
            sortDescending));
    }

    [HttpPatch("{id:int}/read")]
    [Authorize(Roles = MdmsRoles.All)]
    public async Task<IActionResult> SetReadState(int id, NotificationReadRequest request, CancellationToken cancellationToken)
    {
        var customerId = IsEndUser ? CustomerScopeId : null;
        int? zoneId = null;
        if (IsEndUser && customerId is null) return Forbid();
        var result = await management.SetNotificationReadAsync(id, request.IsRead, customerId, zoneId, cancellationToken);
        return result.NotFound ? NotFound() : result.Succeeded ? NoContent() : Forbid();
    }

    [HttpPost("read-all")]
    [Authorize(Roles = MdmsRoles.All)]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        var customerId = IsEndUser ? CustomerScopeId : null;
        int? zoneId = null;
        if (IsEndUser && customerId is null) return Forbid();
        var count = await management.SetAllNotificationsReadAsync(customerId, zoneId, cancellationToken);
        return Ok(new { updatedCount = count });
    }
}

public sealed record NotificationReadRequest(bool IsRead);
