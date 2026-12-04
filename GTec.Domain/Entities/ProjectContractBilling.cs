using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案合約請款 / 計價紀錄。
    /// 第一版主要供上包合約計價與發票追蹤，後續可延伸為跨合約請款管理。
    /// </summary>
    public class ProjectContractBilling
    {
        public int Id { get; set; }
        public int ProjectContractId { get; set; }
        public string BillingNo { get; set; } = null!;
        public DateTime? BillingDate { get; set; }
        public int? BillingPeriodNo { get; set; }
        public string BillingName { get; set; } = null!;
        public decimal BillingAmount { get; set; }
        public decimal? TaxAmount { get; set; }
        public decimal? TotalAmount { get; set; }
        public string? InvoiceNo { get; set; }
        public DateTime? InvoiceDate { get; set; }
        public decimal? InvoiceAmount { get; set; }
        public decimal? RetentionAmount { get; set; }
        public string BillingStatusCode { get; set; } = null!;
        public DateTime? ExpectedPaymentDate { get; set; }
        public DateTime? ActualPaymentDate { get; set; }
        public DateTime? NextBillingDate { get; set; }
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
