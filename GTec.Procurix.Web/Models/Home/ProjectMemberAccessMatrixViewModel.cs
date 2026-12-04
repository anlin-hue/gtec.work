namespace GTec.Procurix.Web.Models.Home
{
    public sealed class ProjectMemberAccessMatrixViewModel
    {
        public IReadOnlyList<ProjectMemberAccessRoleViewModel> MemberRoles { get; init; } = Array.Empty<ProjectMemberAccessRoleViewModel>();
        public IReadOnlyList<ProjectPermissionMatrixColumnViewModel> Permissions { get; init; } = Array.Empty<ProjectPermissionMatrixColumnViewModel>();
        public int TotalMemberRecords { get; init; }
        public int ActiveMemberRecords { get; init; }
        public int ProjectCount { get; init; }
        public int SeededPermissionCount { get; init; }
        public int MatchingRoleCount { get; init; }
    }

    public sealed class ProjectMemberAccessRoleViewModel
    {
        public int Id { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string? Description { get; init; }
        public int SortOrder { get; init; }
        public bool IsActive { get; init; }
        public int MemberRecordCount { get; init; }
        public int ActiveMemberRecordCount { get; init; }
        public string PermissionSummary { get; init; } = string.Empty;
        public IReadOnlyList<string> GrantedPermissionCodes { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> PresetPermissionCodes { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> MissingPermissionCodes { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> ExtraPermissionCodes { get; init; } = Array.Empty<string>();
        public bool MatchesPreset => MissingPermissionCodes.Count == 0 && ExtraPermissionCodes.Count == 0;
    }

    public sealed class ProjectPermissionMatrixColumnViewModel
    {
        public int Id { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string ShortName { get; init; } = string.Empty;
        public string GroupName { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public bool IsExistingPermission { get; init; }
        public bool ExistsInDatabase { get; init; }
    }
}
