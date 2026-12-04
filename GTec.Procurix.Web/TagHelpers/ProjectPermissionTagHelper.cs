using GTec.Procurix.Web.Authorization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace GTec.Procurix.Web.TagHelpers
{
    /// <summary>
    /// 依專案範圍權限隱藏前端操作入口。後端 ProjectPermissionAttribute 仍為最終安全邊界。
    /// </summary>
    [HtmlTargetElement(Attributes = ProjectPermissionAttributeName + "," + ProjectIdAttributeName)]
    public sealed class ProjectPermissionTagHelper : TagHelper
    {
        private const string ProjectPermissionAttributeName = "project-permission";
        private const string ProjectIdAttributeName = "project-id";

        private readonly IProjectPagePermissionService _projectPagePermissionService;

        public ProjectPermissionTagHelper(IProjectPagePermissionService projectPagePermissionService)
        {
            _projectPagePermissionService = projectPagePermissionService;
        }

        [HtmlAttributeName(ProjectPermissionAttributeName)]
        public string PermissionCode { get; set; } = string.Empty;

        [HtmlAttributeName(ProjectIdAttributeName)]
        public int ProjectId { get; set; }

        [ViewContext]
        [HtmlAttributeNotBound]
        public ViewContext ViewContext { get; set; } = null!;

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            if (ProjectId <= 0 || string.IsNullOrWhiteSpace(PermissionCode))
            {
                output.SuppressOutput();
                return;
            }

            var permissions = await _projectPagePermissionService.GetAsync(
                ViewContext.HttpContext.User,
                ProjectId,
                ViewContext.HttpContext.RequestAborted);

            if (!permissions.Has(PermissionCode))
            {
                output.SuppressOutput();
            }
        }
    }
}
