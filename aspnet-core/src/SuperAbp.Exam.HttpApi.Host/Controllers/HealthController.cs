using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;

namespace SuperAbp.Exam.Controllers;

[AllowAnonymous]
public class HealthController : AbpControllerBase
{
    [HttpGet("/health")]
    public IActionResult Get()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new { status = "ok" });
    }
}
