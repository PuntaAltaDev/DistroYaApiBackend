using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CommerceApi.Core.Controllers;
[ApiController]
[Authorize(Policy = "RequireClient")]
[Route("api/client")]
public class ClientController : BaseApiController
{
    [HttpGet("orders")]
    public IActionResult GetClientOrders()
    {
        return Ok(new { message = "Órdenes del cliente." });
    }
}