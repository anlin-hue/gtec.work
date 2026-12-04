namespace GTec.Domain.Entities
{
    public class Permission
    {
        public int Id { get; set; }
        public string ModuleCode { get; set; } = null!;
        public string PermissionCode { get; set; } = null!;
        public string PermissionName { get; set; } = null!;
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsSystemPermission { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
        public ICollection<ProjectMemberRolePermission> ProjectMemberRolePermissions { get; set; } = new List<ProjectMemberRolePermission>();
    }
}
