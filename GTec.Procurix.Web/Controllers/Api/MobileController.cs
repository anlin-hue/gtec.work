using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Controllers.Api;

[ApiController]
[Route("api/mobile")]
public sealed class MobileController : ControllerBase
{
    [HttpGet("health")]
    [AllowAnonymous]
    public IActionResult Health()
    {
        return Ok(new
        {
            status = "OK",
            service = "GTec.Procurix.MobileApi",
            serverTimeUtc = DateTimeOffset.UtcNow
        });
    }

    [HttpGet("bootstrap")]
    [Authorize]
    public IActionResult Bootstrap()
    {
        return Ok(new
        {
            authenticated = true,
            userName = User.Identity?.Name,
            serverTimeUtc = DateTimeOffset.UtcNow
        });
    }
}
