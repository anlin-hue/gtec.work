using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectProgressLogListItemDto
    {
        public int Id { get; set; }
        public int ProjectProgressId { get; set; }
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public string ProgressTitle { get; set; } = string.Empty;
        public string ChangeType { get; set; } = string.Empty;
        public decimal? OldProgressPercent { get; set; }
        public decimal? NewProgressPercent { get; set; }
        public string? OldProgressStatusCode { get; set; }
        public string? NewProgressStatusCode { get; set; }
        public string? OldProgressStatusName { get; set; }
        public string? NewProgressStatusName { get; set; }
        public decimal? OldWeightPercent { get; set; }
        public decimal? NewWeightPercent { get; set; }
        public int? OldResponsibleEmployeeId { get; set; }
        public int? NewResponsibleEmployeeId { get; set; }
        public string? OldResponsibleEmployeeName { get; set; }
        public string? NewResponsibleEmployeeName { get; set; }
        public DateTime? OldActualStartDate { get; set; }
        public DateTime? NewActualStartDate { get; set; }
        public DateTime? OldActualEndDate { get; set; }
        public DateTime? NewActualEndDate { get; set; }
        public bool? OldIsActive { get; set; }
        public bool? NewIsActive { get; set; }
        public string? ChangeNote { get; set; }
        public int? ChangedById { get; set; }
        public string? ChangedByName { get; set; }
        public DateTime ChangedAt { get; set; }
    }
}
