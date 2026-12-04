using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案合約條件資料：工期、計價日、付款條件、履約票、預付款、進度款、尾款與保固。
    /// </summary>
    public class ProjectContractTerm
    {
        public int Id { get; set; }
        public int ProjectContractId { get; set; }
        public string? ConstructionPeriodText { get; set; }
        public string? BillingDayText { get; set; }
        public string? PaymentTermText { get; set; }
        public string? PerformanceBondText { get; set; }
        public string? AdvancePaymentText { get; set; }
        public string? ProgressPaymentText { get; set; }
        public string? RetentionPaymentText { get; set; }
        public string? WarrantyText { get; set; }
        public decimal? GuaranteeAmount { get; set; }
        public DateTime? WarrantyStartDate { get; set; }
        public DateTime? WarrantyEndDate { get; set; }
        public string? Description { get; set; }
        public int? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
