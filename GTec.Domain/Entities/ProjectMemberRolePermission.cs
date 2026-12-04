namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案成員角色可在單一專案範圍內使用的功能權限。
    /// MemberRoleId 對應 cmn.CodeList / PROJECT_MEMBER_ROLE；PermissionId 對應 auth.Permission。
    /// </summary>
    public class ProjectMemberRolePermission
    {
        public long Id { get; set; }
        public int MemberRoleId { get; set; }
        public int PermissionId { get; set; }
        public bool IsActive { get; set; } = true;
        public long? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public long? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }

        public CommonCode MemberRole { get; set; } = null!;
        public Permission Permission { get; set; } = null!;
    }
}
