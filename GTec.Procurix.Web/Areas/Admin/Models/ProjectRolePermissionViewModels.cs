namespace GTec.Procurix.Web.Areas.Admin.Models
{
    public sealed class ProjectRolePermissionEditViewModel
    {
        public int SelectedMemberRoleId { get; set; }
        public string SelectedRoleCode { get; set; } = string.Empty;
        public string SelectedRoleName { get; set; } = string.Empty;
        public string? SelectedRoleDescription { get; set; }
        public string PresetSummary { get; set; } = string.Empty;
        public bool SelectedRoleIsActive { get; set; }
        public List<int> SelectedPermissionIds { get; set; } = new();
        public List<ProjectRolePermissionRoleItemViewModel> Roles { get; set; } = new();
        public List<ProjectRolePermissionGroupViewModel> Groups { get; set; } = new();
        public List<string> MissingPresetPermissionCodes { get; set; } = new();
        public List<string> ExtraPermissionCodes { get; set; } = new();

        public int CurrentPermissionCount => Groups.Sum(x => x.Permissions.Count(y => y.IsSelected));
        public int PresetPermissionCount => Groups.Sum(x => x.Permissions.Count(y => y.IsPreset));
        public bool MatchesPreset => MissingPresetPermissionCodes.Count == 0 && ExtraPermissionCodes.Count == 0;
    }

    public sealed class ProjectRolePermissionRoleItemViewModel
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public int CurrentPermissionCount { get; set; }
        public int PresetPermissionCount { get; set; }
        public bool MatchesPreset { get; set; }
    }

    public sealed class ProjectRolePermissionGroupViewModel
    {
        public string GroupName { get; set; } = string.Empty;
        public List<ProjectRolePermissionItemViewModel> Permissions { get; set; } = new();
    }

    public sealed class ProjectRolePermissionItemViewModel
    {
        public int Id { get; set; }
        public string PermissionCode { get; set; } = string.Empty;
        public string PermissionName { get; set; } = string.Empty;
        public string ShortName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public bool ExistsInDatabase { get; set; }
        public bool IsSelected { get; set; }
        public bool IsPreset { get; set; }
    }
}
