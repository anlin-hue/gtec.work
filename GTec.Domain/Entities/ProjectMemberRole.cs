using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案成員角色指派。
    /// 一位專案成員可以擁有多個 PROJECT_MEMBER_ROLE；角色主檔仍由 cmn.CodeList 維護。
    /// </summary>
    public class ProjectMemberRole
    {
        public long Id { get; set; }
        public long ProjectMemberId { get; set; }
        public int MemberRoleId { get; set; }
        public bool IsPrimary { get; set; }
        public bool IsActive { get; set; } = true;
        public long? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public long? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }

        public ProjectMember ProjectMember { get; set; } = null!;
        public CommonCode MemberRole { get; set; } = null!;
    }
}
