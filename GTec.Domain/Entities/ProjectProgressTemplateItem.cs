using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案進度範本明細。
    /// </summary>
    public class ProjectProgressTemplateItem
    {
        public int Id { get; set; }
        public int TemplateId { get; set; }
        public string ProgressTypeCode { get; set; } = null!;
        public string Title { get; set; } = null!;
        public string? Description { get; set; }
        public decimal WeightPercent { get; set; }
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
