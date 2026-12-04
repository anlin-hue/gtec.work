using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案成員。
    /// 以員工主檔為核心，記錄員工在專案中的參與期間；角色由 ProjectMemberRoles 一對多維護。
    /// </summary>
    public class ProjectMember
    {
        public long Id { get; set; }
        public int ProjectId { get; set; }
        public int EmployeeId { get; set; }
        public int MemberRoleId { get; set; }
        public bool IsPrimary { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public long? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public long? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }

        public ICollection<ProjectMemberRole> ProjectMemberRoles { get; set; } = new List<ProjectMemberRole>();
    }
}
