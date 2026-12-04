namespace GTec.Procurix.Web.Models.Home
{
    public sealed class GroupPermissionMatrixViewModel
    {
        public IReadOnlyList<GroupPermissionRoleViewModel> Roles { get; init; } = Array.Empty<GroupPermissionRoleViewModel>();
        public IReadOnlyList<GroupPermissionItemViewModel> Permissions { get; init; } = Array.Empty<GroupPermissionItemViewModel>();
        public ISet<string> AssignedKeys { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class GroupPermissionRoleViewModel
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public int UserCount { get; init; }
        public int PermissionCount { get; init; }
    }

    public sealed class GroupPermissionItemViewModel
    {
        public int Id { get; init; }
        public string ModuleCode { get; init; } = string.Empty;
        public string PermissionCode { get; init; } = string.Empty;
        public string PermissionName { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public bool IsActive { get; init; }
    }
}
