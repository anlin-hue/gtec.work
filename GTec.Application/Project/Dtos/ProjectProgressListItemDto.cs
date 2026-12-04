using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectProgressListItemDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string ProgressTypeCode { get; set; } = string.Empty;
        public string ProgressTypeName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? ResponsibleEmployeeId { get; set; }
        public string? ResponsibleEmployeeNo { get; set; }
        public string? ResponsibleEmployeeName { get; set; }
        public string? ResponsibleDepartmentName { get; set; }
        public string ProgressStatusCode { get; set; } = string.Empty;
        public string ProgressStatusName { get; set; } = string.Empty;
        public decimal WeightPercent { get; set; }
        public decimal ProgressPercent { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public bool IsDelayed { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
    }
}
