using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa")]
[Authorize]
public sealed class EnvironmentController : Controller
{
    [HttpGet("/Pwa/Environment")]
    [HttpGet("/Pwa/EnvironmentTest")]
    public IActionResult Index() => View();
}
