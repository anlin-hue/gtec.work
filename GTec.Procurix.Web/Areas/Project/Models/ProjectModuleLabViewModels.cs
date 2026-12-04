using GTec.Application.Project.Dtos;

namespace GTec.Procurix.Web.Areas.Project.Models
{
    public class ProjectModuleLabIndexViewModel
    {
        public int? ProjectId { get; set; }
        public ProjectDto? Project { get; set; }
        public IReadOnlyList<ProjectListItemDto> AvailableProjects { get; set; } = Array.Empty<ProjectListItemDto>();
        public IReadOnlyList<ProjectModuleLabScenarioViewModel> Scenarios { get; set; } = Array.Empty<ProjectModuleLabScenarioViewModel>();
        public IReadOnlyList<ProjectModuleLabModuleViewModel> Modules { get; set; } = Array.Empty<ProjectModuleLabModuleViewModel>();
        public IReadOnlyList<ProjectModuleLabNoticeViewModel> Notices { get; set; } = Array.Empty<ProjectModuleLabNoticeViewModel>();
    }

    public class ProjectModuleLabScenarioDetailViewModel
    {
        public int? ProjectId { get; set; }
        public ProjectDto? Project { get; set; }
        public ProjectModuleLabScenarioViewModel Scenario { get; set; } = new();
        public IReadOnlyList<ProjectModuleLabStepViewModel> Steps { get; set; } = Array.Empty<ProjectModuleLabStepViewModel>();
        public IReadOnlyList<ProjectModuleLabLinkViewModel> EntryLinks { get; set; } = Array.Empty<ProjectModuleLabLinkViewModel>();
        public IReadOnlyList<string> TestDataNotes { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> AcceptanceCriteria { get; set; } = Array.Empty<string>();
    }

    public class ProjectModuleLabScenarioViewModel
    {
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string BadgeText { get; set; } = string.Empty;
        public string BadgeClass { get; set; } = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-outline";
        public string IconClass { get; set; } = "ki-filled ki-abstract-14";
        public int SortOrder { get; set; }
    }

    public class ProjectModuleLabModuleViewModel
    {
        public string GroupName { get; set; } = string.Empty;
        public string ModuleName { get; set; } = string.Empty;
        public string Scope { get; set; } = string.Empty;
        public string EntryController { get; set; } = string.Empty;
        public string EntryAction { get; set; } = "Index";
        public bool RequiresFormalProject { get; set; }
        public bool RequiresProjectId { get; set; } = true;
        public string ExpectedResult { get; set; } = string.Empty;
    }

    public class ProjectModuleLabStepViewModel
    {
        public int StepNo { get; set; }
        public string Action { get; set; } = string.Empty;
        public string ExpectedResult { get; set; } = string.Empty;
        public string? Remark { get; set; }
    }

    public class ProjectModuleLabLinkViewModel
    {
        public string Text { get; set; } = string.Empty;
        public string Controller { get; set; } = string.Empty;
        public string Action { get; set; } = "Index";
        public string? RouteName { get; set; }
        public object? RouteValue { get; set; }
        public string IconClass { get; set; } = "ki-filled ki-arrow-right";
        public bool RequiresProjectId { get; set; } = true;
    }

    public class ProjectModuleLabNoticeViewModel
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string IconClass { get; set; } = "ki-filled ki-information-2";
        public string BadgeText { get; set; } = string.Empty;
    }
}
