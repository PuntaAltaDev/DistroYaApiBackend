using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CommerceApi.Core.Controllers;
[ApiController]
[Authorize(Policy = "RequireProvider")]
[Route("api/provider")]
public class ProviderController : BaseApiController
{
    [HttpGet("catalog")]
    public IActionResult GetProviderCatalog()
    {
        return Ok(new { message = "Catálogo exclusivo para proveedores." });
    }
}