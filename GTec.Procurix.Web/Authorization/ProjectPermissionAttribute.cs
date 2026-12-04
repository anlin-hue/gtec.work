using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GTec.Procurix.Web.Authorization
{
    /// <summary>
    /// 在 MVC model binding 完成後、Action 執行前，以真正所屬 ProjectId 執行專案範圍授權。
    /// Comparison* 可防止 POST 表單竄改父層識別碼後將資料移往其他專案。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class ProjectPermissionAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
    {
        public ProjectPermissionAttribute(
            string permissionCode,
            ProjectResourceType resourceType,
            string argumentName)
        {
            PermissionCode = permissionCode;
            ResourceType = resourceType;
            ArgumentName = argumentName;
        }

        public string PermissionCode { get; }
        public ProjectResourceType ResourceType { get; }
        public string ArgumentName { get; }
        public string? PropertyName { get; set; }

        public ProjectResourceType ComparisonResourceType { get; set; } = ProjectResourceType.None;
        public string? ComparisonArgumentName { get; set; }
        public string? ComparisonPropertyName { get; set; }
        public bool AllowGlobalPermissionWhenResourceMissing { get; set; }

        public int Order => int.MinValue + 100;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (context.HttpContext.User.Identity?.IsAuthenticated != true)
            {
                context.Result = new ChallengeResult();
                return;
            }

            var resolver = context.HttpContext.RequestServices.GetRequiredService<IProjectResourceResolver>();
            var resolution = await resolver.ResolveAsync(
                context.ActionArguments,
                ResourceType,
                ArgumentName,
                PropertyName,
                context.HttpContext.RequestAborted);

            if (!resolution.IsResolved)
            {
                if (AllowGlobalPermissionWhenResourceMissing)
                {
                    var globalAuthorizationService = context.HttpContext.RequestServices
                        .GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
                    var globalResult = await globalAuthorizationService.AuthorizeAsync(
                        context.HttpContext.User,
                        resource: null,
                        policyName: PermissionCode);

                    if (globalResult.Succeeded)
                    {
                        await next();
                        return;
                    }

                    context.Result = new ForbidResult();
                    return;
                }

                context.Result = new BadRequestObjectResult(resolution.ErrorMessage ?? "無法判斷專案授權範圍。");
                return;
            }

            if (!resolution.ResourceExists || !resolution.ProjectId.HasValue)
            {
                context.Result = new NotFoundResult();
                return;
            }

            if (ComparisonResourceType != ProjectResourceType.None)
            {
                if (string.IsNullOrWhiteSpace(ComparisonArgumentName))
                {
                    context.Result = new BadRequestObjectResult("專案授權比較參數未設定。");
                    return;
                }

                var comparison = await resolver.ResolveAsync(
                    context.ActionArguments,
                    ComparisonResourceType,
                    ComparisonArgumentName,
                    ComparisonPropertyName,
                    context.HttpContext.RequestAborted);

                if (!comparison.IsResolved)
                {
                    context.Result = new BadRequestObjectResult(comparison.ErrorMessage ?? "無法驗證提交資料的專案範圍。");
                    return;
                }

                if (!comparison.ResourceExists || !comparison.ProjectId.HasValue)
                {
                    context.Result = new NotFoundResult();
                    return;
                }

                if (comparison.ProjectId.Value != resolution.ProjectId.Value)
                {
                    context.Result = new BadRequestObjectResult("提交資料與原始資料所屬專案不一致。");
                    return;
                }
            }

            var authorizationService = context.HttpContext.RequestServices.GetRequiredService<IProjectAuthorizationService>();
            var isAllowed = await authorizationService.AuthorizeAsync(
                context.HttpContext.User,
                resolution.ProjectId.Value,
                PermissionCode,
                context.HttpContext.RequestAborted);

            if (!isAllowed)
            {
                context.Result = new ForbidResult();
                return;
            }

            context.HttpContext.Items[ProjectAuthorizationHttpContextKeys.ProjectId] = resolution.ProjectId.Value;
            await next();
        }
    }

    public static class ProjectAuthorizationHttpContextKeys
    {
        public const string ProjectId = "GTec.ProjectAuthorization.ProjectId";
    }
}
