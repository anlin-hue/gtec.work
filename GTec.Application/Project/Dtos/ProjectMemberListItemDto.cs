using System;
using System.Collections.Generic;

namespace GTec.Application.Project.Dtos
{
    public class ProjectMemberListItemDto
    {
        public long Id { get; set; }
        public int ProjectId { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeNo { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string EmployeeEmail { get; set; } = string.Empty;
        public string? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public string? JobTitle { get; set; }
        public List<ProjectMemberRoleListItemDto> MemberRoles { get; set; } = new();
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public bool CanDelete { get; set; } = true;
        public string? DeleteBlockedReason { get; set; }
        public bool IsPrimaryProjectManager { get; set; }
        public bool IsEffectiveProjectManager { get; set; }
    }
}
