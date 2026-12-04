using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案合約變更紀錄：追加、追減與其他合約金額異動。
    /// </summary>
    public class ProjectContractChange
    {
        public int Id { get; set; }
        public int ProjectContractId { get; set; }
        public string ChangeNo { get; set; } = null!;
        public string ChangeTypeCode { get; set; } = null!;
        public DateTime? ChangeDate { get; set; }
        public decimal ChangeAmount { get; set; }
        public decimal? OriginalContractAmount { get; set; }
        public decimal? NewContractAmount { get; set; }
        public bool HasChangeApplication { get; set; }
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public int? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
