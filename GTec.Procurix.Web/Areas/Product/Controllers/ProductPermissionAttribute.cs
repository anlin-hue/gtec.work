using GTec.Procurix.Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GTec.Procurix.Web.Areas.Product.Controllers;

/// <summary>Use existing policies and the existing standard 403 view for Desktop mutations.
/// Rendering directly avoids status-code re-execution of a POST against the GET-only Error route.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ProductPermissionAttribute(string policy) : Attribute, IAsyncAuthorizationFilter, IOrderedFilter
{
    public int Order => -1000;
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var services = context.HttpContext.RequestServices;
        if ((await services.GetRequiredService<IAuthorizationService>().AuthorizeAsync(context.HttpContext.User, policy)).Succeeded) return;
        context.Result = Forbidden(new ControllerContext(context));
    }

    internal static IActionResult Forbidden(ControllerContext context)
    {
        var error = ActivatorUtilities.CreateInstance<ErrorController>(context.HttpContext.RequestServices);
        error.ControllerContext = context;
        var result = (ViewResult)error.StatusCodePage(StatusCodes.Status403Forbidden);
        result.ViewName = "~/Views/Error/Standard.cshtml";
        return result;
    }
}
