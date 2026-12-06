using MDMS.Application;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

/// <summary>Read endpoints for audit history.</summary>
[Route("api/audit-logs")]
public sealed class AuditLogsController(IReadService service) : ApiControllerBase(service)
{
    /// <summary>Lists audit events, optionally filtered by entity type.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PageResponse<AuditLogResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PageResponse<AuditLogResponse>>> GetAll(int page = 1, int pageSize = 25, string? entityType = null, CancellationToken cancellationToken = default)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);
        return Ok(await ReadService.GetAuditLogsAsync(page, pageSize, entityType, cancellationToken));
    }
}
