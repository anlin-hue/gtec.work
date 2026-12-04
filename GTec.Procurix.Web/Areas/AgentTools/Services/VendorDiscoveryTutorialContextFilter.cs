using System.Security.Claims;
using GTec.Procurix.Web.Areas.AgentTools.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GTec.Procurix.Web.Areas.AgentTools.Services;

/// <summary>
/// Keeps an explicitly activated Vendor Discovery Tutorial Execution Mode attached to relevant MVC pages.
/// The Tutorial Session itself is persisted independently in the database; merely having an in-progress
/// Session does not activate the interactive bar. Execution Mode begins only after the user chooses
/// Start/Continue Interactive Tutorial and ends on explicit exit, completion, or browser-session expiry.
/// </summary>
public sealed class VendorDiscoveryTutorialContextFilter(
    VendorDiscoveryTutorialRuntime tutorialRuntime,
    VendorDiscoveryTutorialUiAdapter tutorialUiAdapter) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();

        if (!tutorialRuntime.IsInteractiveEnabled || context.HttpContext.User.Identity?.IsAuthenticated != true)
            return;

        var area = context.RouteData.Values["area"]?.ToString() ?? string.Empty;
        var controllerName = context.RouteData.Values["controller"]?.ToString() ?? string.Empty;
        var actionName = context.RouteData.Values["action"]?.ToString() ?? string.Empty;

        if (!IsTutorialAwareRoute(area, controllerName))
            return;

        var userId = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId) || executed.Controller is not Controller controller)
            return;

        var tutorial = await tutorialRuntime.GetActiveContextAsync(userId, context.HttpContext.RequestAborted);
        if (tutorial == null)
            return;

        controller.ViewData["TutorialExecutionContext"] = tutorial;
        controller.ViewData["TutorialFrameworkUiConfig"] = tutorialUiAdapter.Build();
        controller.ViewData["TutorialUnexpectedNavigation"] = !IsExpectedLocation(tutorial, area, controllerName, actionName);
    }

    private static bool IsTutorialAwareRoute(string area, string controller)
    {
        return (string.Equals(area, "AgentTools", StringComparison.OrdinalIgnoreCase)
                && string.Equals(controller, "VendorDiscovery", StringComparison.OrdinalIgnoreCase))
            || (string.Equals(area, "Masters", StringComparison.OrdinalIgnoreCase)
                && string.Equals(controller, "Vendors", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsExpectedLocation(
        VendorDiscoveryTutorialExecutionContextVm tutorial,
        string area,
        string controller,
        string action)
    {
        if (string.Equals(area, "Masters", StringComparison.OrdinalIgnoreCase)
            && string.Equals(controller, "Vendors", StringComparison.OrdinalIgnoreCase))
        {
            return tutorial.StepCode == "S05-04";
        }

        if (!string.Equals(controller, "VendorDiscovery", StringComparison.OrdinalIgnoreCase))
            return false;

        return tutorial.StepCode switch
        {
            "S01-01" => action == "Index",
            "S01-02" => action is "Index" or "Create" or "Edit",
            "S01-03" or "S01-04" => action == "Edit",
            "S02-01" or "S02-02" or "S02-03" or "S02-04" => action == "Edit",
            "S03-01" => action == "Edit",
            "S03-02" or "S03-03" => action == "Details",
            "S03-04" => action is "Details" or "Edit" or "Research",
            "S04-01" => action == "Details",
            "S04-02" or "S04-03" or "S04-04" => action is "CandidateDetails" or "Details",
            "S05-01" or "S05-02" => action == "CandidateDetails",
            "S05-03" => action is "CandidateDetails" or "DuplicateVendors",
            "S05-04" => action is "CandidateDetails" or "DuplicateVendors" or "LinkVendor",
            "S06-01" => action == "Index",
            "S06-02" => action == "Details",
            "S06-03" => action is "Details" or "ExportComparisonPdf" or "ExportComparisonExcel",
            "S06-04" => action is "Details" or "Clone" or "Research" or "Edit",
            "S06-05" => action == "Index",
            _ => true
        };
    }
}
