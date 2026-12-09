using MDMS.Application;
using MDMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/notifications")]
public sealed class NotificationsController(IReadService readService, IManagementService management) : ApiControllerBase(readService)
{
    [HttpGet]
    [Authorize(Roles = MdmsRoles.All)]
    [ProducesResponseType(typeof(PageResponse<NotificationResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<NotificationResponse>>> GetAll(
        int page = 1,
        int pageSize = 25,
        int? customerId = null,
        int? zoneId = null,
        bool? isRead = null,
        string? search = null,
        string? sortBy = null,
        bool sortDescending = true,
        CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        if (IsEndUser)
        {
            customerId = CustomerScopeId;
            if (customerId is null) return Forbid();
            zoneId = null;
        }
        else if (IsZoneAdmin)
        {
            zoneId = ZoneScopeId;
            if (zoneId is null) return Forbid();
            customerId = null;
        }
        else if (!IsEnterpriseAdmin)
        {
            return Forbid();
        }

        return Ok(await ReadService.GetNotificationsAsync(page, pageSize, customerId, zoneId, isRead,
            cancellationToken, search, sortBy, sortDescending));
    }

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
        if (CustomerScopeId is not int customerId) return Forbid();
        return Ok(await ReadService.GetUnifiedNotificationsAsync(
            customerId,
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
        var (customerId, zoneId) = GetScope();
        if (IsEndUser && customerId is null || IsZoneAdmin && zoneId is null) return Forbid();
        var result = await management.SetNotificationReadAsync(id, request.IsRead, customerId, zoneId, cancellationToken);
        return result.NotFound ? NotFound() : result.Succeeded ? NoContent() : Forbid();
    }

    [HttpPost("read-all")]
    [Authorize(Roles = MdmsRoles.All)]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        var (customerId, zoneId) = GetScope();
        if (IsEndUser && customerId is null || IsZoneAdmin && zoneId is null) return Forbid();
        var count = await management.SetAllNotificationsReadAsync(customerId, zoneId, cancellationToken);
        return Ok(new { updatedCount = count });
    }

    private (int? CustomerId, int? ZoneId) GetScope() =>
        IsEndUser ? (CustomerScopeId, null) :
        IsZoneAdmin ? (null, ZoneScopeId) : (null, null);
}

public sealed record NotificationReadRequest(bool IsRead);
