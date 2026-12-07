using MDMS.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using MDMS.Infrastructure.Identity;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for audit history.</summary>
[Route("api/audit-logs")]
public sealed class AuditLogsController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists audit events, optionally filtered by entity type.</summary>
    [HttpGet]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    [ProducesResponseType(typeof(PageResponse<AuditLogResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<AuditLogResponse>>> GetAll(int page = 1, int pageSize = 25, string? entityType = null, string? actor = null, string? action = null, DateTimeOffset? from = null, DateTimeOffset? to = null, string? sortBy = null, bool sortDescending = true, string? search = null, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        if (from.HasValue && to.HasValue && to < from) return BadRequest(new ProblemDetails { Title = "The date range is invalid." });
        return Ok(await ReadService.GetAuditLogsAsync(page, pageSize, entityType, cancellationToken, actor, action, from, to, sortBy, sortDescending, search));
    }
}
