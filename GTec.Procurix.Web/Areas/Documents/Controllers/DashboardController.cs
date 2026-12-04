using GTec.Procurix.Web.Infrastructure.DocumentDashboards;
using GTec.Procurix.Web.Models.DocumentDashboards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Documents.Controllers;
[Area("Documents")]
[Authorize(Policy = "Documents.Documents.View")]
[Route("Documents/[controller]/[action]")]
public sealed class DashboardController(ModuleDashboardQuery query, IAuthorizationService authorization) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CompanyDashboardFilter filter, CancellationToken cancellationToken)
    {
        var model = await query.CompanyAsync(filter, Url.Action(nameof(Index))!, cancellationToken);
        if ((await authorization.AuthorizeAsync(User, null, "Documents.Documents.Create")).Succeeded
            && GTec.Application.Documents.InternalDocumentManagementScope.FromPrincipal(User).HasAnyManagementScope)
            model.QuickLinks.Add(new("Dashboard.CreateCompany", Url.Action("Create", "Documents", new { area = "Documents" })!));
        foreach (var row in model.Rows)
            row.DetailUrl = Url.Action("Details", "Documents", new { area = "Documents", id = row.Id, returnUrl = model.Url() });
        return View(model);
    }
}
