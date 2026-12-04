using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 專案合約主檔。
    /// 合約 CRUD 集中於合約管理模組，專案明細僅供檢視該專案相關合約。
    /// </summary>
    public class ProjectContract
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string ContractTypeCode { get; set; } = null!;
        public string ContractNo { get; set; } = null!;
        public string ContractName { get; set; } = null!;

        /// <summary>
        /// 由已核准採購單轉入下包合約時的來源 PO。
        /// </summary>
        public int? SourcePurchaseOrderId { get; set; }

        /// <summary>
        /// 舊版相容欄位；新資料以 ContractVendorId 為主。
        /// </summary>
        public int? VendorId { get; set; }

        /// <summary>
        /// 業主 / 客戶。
        /// </summary>
        public int? OwnerVendorId { get; set; }

        /// <summary>
        /// 合約對象廠商；上包可為承攬公司，下包為下包 / 分包廠商。
        /// </summary>
        public int? ContractVendorId { get; set; }

        public int? CurrencyId { get; set; }
        public string? ProjectVendorContractNo { get; set; }
        public decimal? OriginalAmount { get; set; }
        public decimal? TaxAmount { get; set; }
        public decimal? TotalAmount { get; set; }
        public decimal? BudgetAmount { get; set; }
        public decimal? ContractAmount { get; set; }
        public decimal? ChangeAmount { get; set; }
        public decimal? FinalContractAmount { get; set; }
        public decimal? BilledAmount { get; set; }
        public decimal? BillingPercent { get; set; }
        public int? InvoiceCount { get; set; }
        public int? BillingPeriodCount { get; set; }
        public DateTime? ContractStartDate { get; set; }
        public DateTime? ContractEndDate { get; set; }
        public DateTime? SignedDate { get; set; }
        public DateTime? NextBillingDate { get; set; }
        public DateTime? ValuationDate { get; set; }
        public DateTime? CompletionDate { get; set; }
        public string ContractStatusCode { get; set; } = null!;
        public string? Description { get; set; }
        public string? Remark { get; set; }
        public bool IsActive { get; set; } = true;
        public int? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
