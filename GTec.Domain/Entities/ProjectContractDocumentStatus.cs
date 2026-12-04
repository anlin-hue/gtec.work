using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案合約文件檢核狀態。
    /// </summary>
    public class ProjectContractDocumentStatus
    {
        public int Id { get; set; }
        public int ProjectContractId { get; set; }
        public bool HasPurchaseOrder { get; set; }
        public bool HasContractDocument { get; set; }
        public bool HasValuationDocument { get; set; }
        public bool HasChangeOrderDocument { get; set; }
        public bool HasRetentionDocument { get; set; }
        public bool HasWarrantyBond { get; set; }
        public bool HasPerformanceBond { get; set; }
        public string? Remark { get; set; }
        public int? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
