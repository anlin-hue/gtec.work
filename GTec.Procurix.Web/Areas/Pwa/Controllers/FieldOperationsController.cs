using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa"), Authorize, Route("Pwa/FieldOperations")]
public sealed class FieldOperationsController : Controller
{
    [HttpGet("")]
    public IActionResult Index() => View();
}
