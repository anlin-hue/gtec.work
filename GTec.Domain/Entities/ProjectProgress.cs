using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案進度項目。
    /// 以工作項目、權重與完成率評估專案總進度。
    /// </summary>
    public class ProjectProgress
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string ProgressTypeCode { get; set; } = null!;
        public string Title { get; set; } = null!;
        public string? Description { get; set; }
        public int? ResponsibleEmployeeId { get; set; }
        public string ProgressStatusCode { get; set; } = null!;
        public decimal WeightPercent { get; set; }
        public decimal ProgressPercent { get; set; }
        public DateTime? PlannedStartDate { get; set; }
        public DateTime? PlannedEndDate { get; set; }
        public DateTime? ActualStartDate { get; set; }
        public DateTime? ActualEndDate { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public int? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
