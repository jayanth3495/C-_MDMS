using MDMS.Application;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase(IReadService readService) : ControllerBase
{
    protected IReadService ReadService { get; } = readService;
    public static (int Page, int PageSize) NormalizePaging(int page, int pageSize) =>
        (Math.Max(1, page), Math.Clamp(pageSize, 1, 100));
}
