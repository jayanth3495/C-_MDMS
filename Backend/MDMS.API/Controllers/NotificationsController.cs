using MDMS.Application;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for customer notifications.</summary>
[Route("api/notifications")]
public sealed class NotificationsController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists notifications with optional customer and read-state filters.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PageResponse<NotificationResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<NotificationResponse>>> GetAll(int page = 1, int pageSize = 25, int? customerId = null, bool? isRead = null, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        return Ok(await ReadService.GetNotificationsAsync(page, pageSize, customerId, isRead, cancellationToken));
    }
}
