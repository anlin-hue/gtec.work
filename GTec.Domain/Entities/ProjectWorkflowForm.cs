namespace GTec.Domain.Entities
{
    public class ProjectWorkflowForm
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string FormTypeCode { get; set; } = null!;
        public string FormNo { get; set; } = null!;
        public int VersionNo { get; set; } = 1;
        public bool IsCurrent { get; set; } = true;
        public int? ReferencedQuotationAuthorizationFormId { get; set; }
        public int? ReferencedBidCostAnalysisFormId { get; set; }
        public string StatusCode { get; set; } = "DRAFT";

        public string? ProjectNoSnapshot { get; set; }
        public string? ProjectNameSnapshot { get; set; }
        public string? TenderAgencySnapshot { get; set; }
        public long? OwnerIdSnapshot { get; set; }
        public long? OrdererIdSnapshot { get; set; }
        public long? ProjectManagerIdSnapshot { get; set; }
        public long? SiteManagerIdSnapshot { get; set; }
        public long? ProjectAssistantIdSnapshot { get; set; }
        public long? ProjectEngineerIdSnapshot { get; set; }

        public DateTime? BidDate { get; set; }
        public DateTime? BidDueDate { get; set; }
        public DateTime? BidOpeningDate { get; set; }
        public decimal? BidAmount { get; set; }
        public decimal? EstimatedCostAmount { get; set; }
        public decimal? QuotationAmount { get; set; }
        public decimal? EstimatedGrossProfitAmount { get; set; }
        public decimal? EstimatedGrossMarginRate { get; set; }

        public string? BidResultCode { get; set; }
        public string? AwardVendorName { get; set; }
        public decimal? AwardAmount { get; set; }
        public DateTime? AwardDate { get; set; }
        public string? ResultReason { get; set; }

        public string? AddressSnapshot { get; set; }
        public DateTime? ContractStartDate { get; set; }
        public DateTime? ContractEndDate { get; set; }
        public DateTime? WarrantyStartDate { get; set; }
        public DateTime? WarrantyEndDate { get; set; }
        public string? Notes { get; set; }
        public string? PayloadJson { get; set; }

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
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public long? CreatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public long? UpdatedById { get; set; }

        public Project? Project { get; set; }
    }
}
