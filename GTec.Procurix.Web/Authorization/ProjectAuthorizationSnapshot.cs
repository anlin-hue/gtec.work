namespace GTec.Procurix.Web.Authorization
{
    public sealed class ProjectAuthorizationSnapshot
    {
        public string UserId { get; init; } = string.Empty;
        public string Email { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public bool UserExists { get; init; }
        public bool UserProfileExists { get; init; }
        public bool UserProfileIsActive { get; init; }
        public int? EmployeeId { get; init; }
        public string? EmployeeName { get; init; }
        public bool EmployeeIsActive { get; init; }

        public int ProjectId { get; init; }
        public bool ProjectExists { get; init; }
        public string ProjectNo { get; init; } = string.Empty;
        public string ProjectName { get; init; } = string.Empty;

        public bool IsSystemAdministrator { get; init; }
        public IReadOnlyList<ProjectAuthorizationSystemRole> SystemRoles { get; init; } = Array.Empty<ProjectAuthorizationSystemRole>();
        public IReadOnlySet<string> GlobalPermissionCodes { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool ProjectMemberExists { get; init; }
        public bool ProjectMemberIsEffective { get; init; }
        public long? ProjectMemberId { get; init; }
        public DateTime? MemberStartDate { get; init; }
        public DateTime? MemberEndDate { get; init; }
        public string? ProjectMemberInactiveReason { get; init; }
        public IReadOnlyList<ProjectAuthorizationMemberRole> ProjectRoles { get; init; } = Array.Empty<ProjectAuthorizationMemberRole>();
        public IReadOnlyDictionary<string, IReadOnlyList<string>> ProjectPermissionSources { get; init; }
            = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlySet<string> EffectivePermissionCodes { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyDictionary<string, IReadOnlyList<string>> EffectivePermissionSources { get; init; }
            = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

        public bool HasPermission(string permissionCode)
        {
            return ProjectExists
                && (IsSystemAdministrator || EffectivePermissionCodes.Contains(permissionCode));
        }

        public IReadOnlyList<string> GetPermissionSources(string permissionCode)
        {
            return EffectivePermissionSources.TryGetValue(permissionCode, out var sources)
                ? sources
                : Array.Empty<string>();
        }
    }

    public sealed class ProjectAuthorizationSystemRole
    {
        public string RoleId { get; init; } = string.Empty;
        public string RoleCode { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
    }

    public sealed class ProjectAuthorizationMemberRole
    {
        public long AssignmentId { get; init; }
        public int MemberRoleId { get; init; }
        public string RoleCode { get; init; } = string.Empty;
        public string RoleName { get; init; } = string.Empty;
        public bool IsPrimary { get; init; }
        public bool IsEffective { get; init; }
        public string? InactiveReason { get; init; }
        public IReadOnlyList<string> PermissionCodes { get; init; } = Array.Empty<string>();
    }
}
