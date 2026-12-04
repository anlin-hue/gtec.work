using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案進度範本主檔。
    /// 用於快速建立標準化的專案進度項目。
    /// </summary>
    public class ProjectProgressTemplate
    {
        public int Id { get; set; }
        public string TemplateCode { get; set; } = null!;
        public string TemplateName { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; } = true;
        public int SortOrder { get; set; }
        public int? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
