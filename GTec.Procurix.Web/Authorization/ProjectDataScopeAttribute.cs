using GTec.Application.Common.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GTec.Procurix.Web.Authorization
{
    /// <summary>
    /// 在功能權限通過後，再檢查合約／請購資料列是否落在 Own、Project 或 All 範圍。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class ProjectDataScopeAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
    {
        public ProjectDataScopeAttribute(
            ProjectScopedDataKind dataKind,
            ProjectResourceType resourceType,
            string argumentName)
        {
            DataKind = dataKind;
            ResourceType = resourceType;
            ArgumentName = argumentName;
        }

        public ProjectScopedDataKind DataKind { get; }
        public ProjectResourceType ResourceType { get; }
        public string ArgumentName { get; }
        public string? PropertyName { get; set; }
        public int Order => int.MinValue + 200;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (context.HttpContext.User.Identity?.IsAuthenticated != true)
            {
                context.Result = new ChallengeResult();
                return;
            }

            var resolver = context.HttpContext.RequestServices.GetRequiredService<IProjectRowScopeResolver>();
            var resolution = await resolver.ResolveAsync(
                context.ActionArguments,
                ResourceType,
                ArgumentName,
                PropertyName,
                context.HttpContext.RequestAborted);

            if (!resolution.IsResolved)
            {
                context.Result = new BadRequestObjectResult(resolution.ErrorMessage ?? "無法判斷資料範圍。");
                return;
            }

            if (!resolution.ResourceExists || !resolution.ProjectId.HasValue)
            {
                context.Result = new NotFoundResult();
                return;
            }

            var scopeService = context.HttpContext.RequestServices.GetRequiredService<IProjectDataScopeService>();
            var access = DataKind == ProjectScopedDataKind.Contract
                ? await scopeService.BuildContractAccessAsync(context.HttpContext.User, resolution.ProjectId.Value, context.HttpContext.RequestAborted)
                : await scopeService.BuildPurchaseRequestAccessAsync(context.HttpContext.User, resolution.ProjectId.Value, context.HttpContext.RequestAborted);

            var scope = access.GetScope(resolution.ProjectId.Value);
            var allowed = scope switch
            {
                ProjectDataScope.All => true,
                ProjectDataScope.Project => true,
                ProjectDataScope.Own when resolution.IsNewResource => true,
                ProjectDataScope.Own when DataKind == ProjectScopedDataKind.Contract =>
                    access.EmployeeId.HasValue && resolution.OwnerEmployeeId.HasValue && access.EmployeeId.Value == resolution.OwnerEmployeeId.Value,
                ProjectDataScope.Own when DataKind == ProjectScopedDataKind.PurchaseRequest =>
                    !string.IsNullOrWhiteSpace(access.UserId) && string.Equals(access.UserId, resolution.OwnerUserId, StringComparison.Ordinal),
                _ => false
            };

            if (!allowed)
            {
                context.Result = new ForbidResult();
                return;
            }

            context.HttpContext.Items[ProjectDataScopeHttpContextKeys.Scope] = scope;
            await next();
        }
    }

    public static class ProjectDataScopeHttpContextKeys
    {
        public const string Scope = "GTec.ProjectAuthorization.DataScope";
    }
}
