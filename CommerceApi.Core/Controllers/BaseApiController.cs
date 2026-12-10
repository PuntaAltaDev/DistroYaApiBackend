using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CommerceApi.Core.Controllers;

[Authorize]
[ApiController]
public abstract class BaseApiController : ControllerBase
{
}