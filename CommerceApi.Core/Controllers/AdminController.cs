using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CommerceApi.Core.Controllers;

[Authorize(Roles = "admin")]
[ApiController]
[Route("api/admin")]
public class AdminController : BaseApiController
{
    [HttpGet("dashboard-metrics")]
    public IActionResult GetMetrics()
    {
        return Ok(new { message = "Acceso concedido al panel de administración." });
    }
}