using GTec.Application.Project;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectWorkflowFormDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string FormTypeCode { get; set; } = string.Empty;
        public string FormTypeName { get; set; } = string.Empty;
        public string FormNo { get; set; } = string.Empty;
        public int VersionNo { get; set; }
        public bool IsCurrent { get; set; }
        public int? ReferencedQuotationAuthorizationFormId { get; set; }
        public int? ReferencedBidCostAnalysisFormId { get; set; }
        public string StatusCode { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public decimal? EstimatedCostAmount { get; set; }
        public decimal? QuotationAmount { get; set; }
        public DateTime? SignatureGeneratedAt { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public DateTime? VoidedAt { get; set; }
        public string? VoidReason { get; set; }
        public string? VoidType { get; set; }
        public string? VersionSource { get; set; }
    }

    public class ProjectWorkflowFormIndexDto
    {
        public int ProjectId { get; set; }
        public ProjectDto? Project { get; set; }
        public IReadOnlyList<ProjectWorkflowFormDto> Forms { get; set; } = Array.Empty<ProjectWorkflowFormDto>();
    }


    public class ProjectWorkflowFormManagementItemDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public string FormTypeCode { get; set; } = string.Empty;
        public string FormTypeName { get; set; } = string.Empty;
        public string FormNo { get; set; } = string.Empty;
        public int VersionNo { get; set; }
        public bool IsCurrent { get; set; }
        public bool IsSelectedForBid { get; set; }
        public string StatusCode { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        public decimal? QuotationAmount { get; set; }
        public DateTime? SignatureGeneratedAt { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public DateTime? VoidedAt { get; set; }
        public string? VersionSource { get; set; }
    }

    public class ProjectWorkflowFormManagementIndexDto
    {
        public string PageTitle { get; set; } = string.Empty;
        public string PageDescription { get; set; } = string.Empty;
        public string FormTypeCode { get; set; } = string.Empty;
        public bool IsBidFinalDocuments { get; set; }
        public IReadOnlyList<ProjectWorkflowFormManagementItemDto> Items { get; set; } = Array.Empty<ProjectWorkflowFormManagementItemDto>();
    }


    public partial class ProjectWorkflowCostItemEditDto
    {
        public string? ItemName { get; set; }

        // Amount 保留為最終採用金額；建議金額與 PM 人工決定旗標由同 namespace 的 partial DTO 定義。
        [Range(typeof(decimal), "0", "9999999999999999")] public decimal? Amount { get; set; }

        // Legacy / Agent metadata retained for backward compatibility only.
        // Quantity / Unit / UnitPrice belong to BOQ detail presentation and are no longer shown as cost-category columns.
        public string? Unit { get; set; }
        [Range(typeof(decimal), "0", "9999999999999999")] public decimal? Quantity { get; set; }
        [Range(typeof(decimal), "0", "9999999999999999")] public decimal? UnitPrice { get; set; }
        public string? Category { get; set; }
        public string? SourceReference { get; set; }
        public string? Notes { get; set; }
    }

    public class ProjectWorkflowFormEditDto
    {
        public int? Id { get; set; }
        [Required]
        public int ProjectId { get; set; }
        [Required]
        public string FormTypeCode { get; set; } = string.Empty;
        public string FormTypeName { get; set; } = string.Empty;
        public string? FormNo { get; set; }
        public int VersionNo { get; set; } = 1;
        public bool IsCurrent { get; set; } = true;
        public int? ReferencedQuotationAuthorizationFormId { get; set; }
        public int? ReferencedBidCostAnalysisFormId { get; set; }
        public string StatusCode { get; set; } = "DRAFT";
        public string StatusName { get; set; } = "草稿";

        [Display(Name = "備標／專案編號")]
        public string? ProjectNoSnapshot { get; set; }
        [Display(Name = "標案／專案名稱")]
        public string? ProjectNameSnapshot { get; set; }
        [Display(Name = "招標機關")]
        public string? TenderAgencySnapshot { get; set; }
        public long? OwnerIdSnapshot { get; set; }
        public long? OrdererIdSnapshot { get; set; }
        public long? ProjectManagerIdSnapshot { get; set; }
        public long? SiteManagerIdSnapshot { get; set; }
        public long? ProjectAssistantIdSnapshot { get; set; }
        public long? ProjectEngineerIdSnapshot { get; set; }

        [Display(Name = "投標日期")]
        [DataType(DataType.Date)] public DateTime? BidDate { get; set; }
        [Display(Name = "截標日期")]
        [DataType(DataType.Date)] public DateTime? BidDueDate { get; set; }
        [Display(Name = "開標日期")]
        [DataType(DataType.Date)] public DateTime? BidOpeningDate { get; set; }
        [Display(Name = "預估／投標金額")]
        [Range(typeof(decimal), "0", "9999999999999999")] public decimal? BidAmount { get; set; }
        [Display(Name = "預估成本")]
        [Range(typeof(decimal), "0", "9999999999999999")] public decimal? EstimatedCostAmount { get; set; }
        [Display(Name = "招標預算")]
        [Range(typeof(decimal), "0", "9999999999999999")] public decimal? QuotationAmount { get; set; }
        [Display(Name = "預估毛利")]
        public decimal? EstimatedGrossProfitAmount { get; set; }
        [Display(Name = "預估毛利率 %")]
        public decimal? EstimatedGrossMarginRate { get; set; }

        public List<ProjectWorkflowCostItemEditDto> CostItems { get; set; } = new();

        [Display(Name = "開標／決標結果")]
        public string? BidResultCode { get; set; }
        [Display(Name = "得標廠商")]
        public string? AwardVendorName { get; set; }
        [Display(Name = "決標金額")]
        [Range(typeof(decimal), "0", "9999999999999999")] public decimal? AwardAmount { get; set; }
        [Display(Name = "決標／得標日期")]
        [DataType(DataType.Date)] public DateTime? AwardDate { get; set; }
        [Display(Name = "結果／結案原因")]
        [StringLength(1000)] public string? ResultReason { get; set; }

        [Display(Name = "工程地址")]
        [StringLength(500)] public string? AddressSnapshot { get; set; }
        [Display(Name = "合約起始日")]
        [DataType(DataType.Date)] public DateTime? ContractStartDate { get; set; }
        [Display(Name = "合約完成日")]
        [DataType(DataType.Date)] public DateTime? ContractEndDate { get; set; }
        [Display(Name = "保固起始日")]
        [DataType(DataType.Date)] public DateTime? WarrantyStartDate { get; set; }
        [Display(Name = "保固完成日")]
        [DataType(DataType.Date)] public DateTime? WarrantyEndDate { get; set; }
        [Display(Name = "說明／備註")]
        [StringLength(2000)] public string? Notes { get; set; }

        public DateTime? SignatureGeneratedAt { get; set; }
        public int? SignaturePdfFileMasterId { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public long? SubmittedById { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public long? ApprovedById { get; set; }
        public int? ApprovedPdfFileMasterId { get; set; }
        public DateTime? VoidedAt { get; set; }
        public long? VoidedById { get; set; }
        public string? VoidReason { get; set; }
        public string? VoidType { get; set; }
        public int? PreviousVersionId { get; set; }
        public string? VersionSource { get; set; }

        public bool IsBidCostAnalysis => string.Equals(FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase);
        public bool CanEdit => StatusCode is "DRAFT" or "READY_FOR_SUBMISSION";
        public bool CanGenerateSignature => IsBidCostAnalysis && StatusCode == "DRAFT";
        public bool CanSubmit => IsBidCostAnalysis ? StatusCode == "READY_FOR_SUBMISSION" : StatusCode is "DRAFT" or "RETURNED";
        public bool CanApprove => StatusCode == "SUBMITTED";
        public bool CanReturn => StatusCode == "SUBMITTED";
        public bool CanDelete => !IsBidCostAnalysis && StatusCode == "DRAFT";
        public bool CanVoid => IsBidCostAnalysis ? StatusCode is "DRAFT" or "READY_FOR_SUBMISSION" or "SUBMITTED" : StatusCode is "SUBMITTED" or "RETURNED";
        public bool CanUploadApprovalDocument => StatusCode == "SUBMITTED";
    }
}
