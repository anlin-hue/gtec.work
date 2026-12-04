using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案進度異動紀錄。
    /// 記錄專案進度的重要欄位異動，提供後續稽核與追蹤。
    /// </summary>
    public class ProjectProgressLog
    {
        public int Id { get; set; }
        public int ProjectProgressId { get; set; }
        public int ProjectId { get; set; }
        public string ChangeType { get; set; } = null!;
        public decimal? OldProgressPercent { get; set; }
        public decimal? NewProgressPercent { get; set; }
        public string? OldProgressStatusCode { get; set; }
        public string? NewProgressStatusCode { get; set; }
        public decimal? OldWeightPercent { get; set; }
        public decimal? NewWeightPercent { get; set; }
        public int? OldResponsibleEmployeeId { get; set; }
        public int? NewResponsibleEmployeeId { get; set; }
        public DateTime? OldActualStartDate { get; set; }
        public DateTime? NewActualStartDate { get; set; }
        public DateTime? OldActualEndDate { get; set; }
        public DateTime? NewActualEndDate { get; set; }
        public bool? OldIsActive { get; set; }
        public bool? NewIsActive { get; set; }
        public string? ChangeNote { get; set; }
        public int? ChangedById { get; set; }
        public DateTime ChangedAt { get; set; }
    }
}
