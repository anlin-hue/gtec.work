namespace GTec.Application.Procurement.PR.Dtos
{
    public class PurchaseRequestDto
    {
        public int Id { get; set; }
        public string PRNumber { get; set; } = default!;
        public DateTime RequestDate { get; set; }
        public DateTime? RequiredDate { get; set; }
        public string? DeliveryLocationCode { get; set; }
        public string? DeliveryLocation { get; set; }
        public int? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public string RequestCategoryCode { get; set; } = "OTHER";

        public int CompanyId { get; set; }
        public string CompanyName { get; set; } = default!;

        public int? ProjectId { get; set; }
        public string ProjectCode { get; set; } = default!;
        public string ProjectName { get; set; } = default!;
        public string? AccountingTypeCode { get; set; }
        public string? AccountingSourceCode { get; set; }
        public int? AccountingDepartmentId { get; set; }
        public string? AccountingCode { get; set; }
        public string? AccountingName { get; set; }

        public string RequestedByUserId { get; set; } = default!;
        public string RequestedByUserName { get; set; } = default!;

        public string Status { get; set; } = default!;
        public string StatusDisplayName { get; set; } = default!;
        public string? Priority { get; set; }

        public string? CurrencyCode { get; set; }
        public decimal? BudgetAmount { get; set; }
        public decimal? TotalAmount { get; set; }

        public string? Description { get; set; }
        public string? Remark { get; set; }

        public string? PaperApprovalNo { get; set; }
        public DateTime? PaperApprovedAt { get; set; }
        public string? PaperApprovedBy { get; set; }
        public int? ProcurementCaseId { get; set; }
        public string? ProcurementNo { get; set; }

        public IReadOnlyList<PurchaseRequestItemDto> Items { get; set; }
            = Array.Empty<PurchaseRequestItemDto>();

        public IReadOnlyList<PurchaseRequestSuggestedVendorDto> SuggestedVendors { get; set; }
            = Array.Empty<PurchaseRequestSuggestedVendorDto>();
    }
}

namespace GTec.Application.Procurement.PR.Dtos
{
    public class PurchaseRequestSuggestedVendorDto
    {
        public int Id { get; set; }
        public int? VendorId { get; set; }
        public string VendorNameSnapshot { get; set; } = string.Empty;
        public string? VendorShortNameSnapshot { get; set; }
        public string? ContactPerson { get; set; }
        public string? ContactPhone { get; set; }
        public decimal? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal? Amount { get; set; }
        public string? Remark { get; set; }
        public bool IsPreferred { get; set; }
        public int SortOrder { get; set; }
    }
}
