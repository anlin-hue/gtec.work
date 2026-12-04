using System;
using System.Collections.Generic;

namespace GTec.Procurix.Web.Areas.Procurement.Models
{

    public class ProcurementQuotationComparisonIndexViewModel
    {
        public ProcurementInquiryCaseViewModel Case { get; set; } = new();
        public List<ProcurementQuotationComparisonHistoryItemViewModel> Items { get; set; } = new();
        public List<ProcurementFinalResultItemViewModel> FinalResultItems { get; set; } = new();
        public int TotalPurchaseRequestItemCount { get; set; }
        public int ResolvedPurchaseRequestItemCount { get; set; }
        public int OutstandingPurchaseRequestItemCount => Math.Max(0, TotalPurchaseRequestItemCount - ResolvedPurchaseRequestItemCount);
        public bool AllPurchaseRequestItemsResolved => TotalPurchaseRequestItemCount > 0 && OutstandingPurchaseRequestItemCount == 0;
        public decimal FinalRecommendedSubtotalAmount => FinalResultItems.Sum(x => x.RecommendedAmount);
        public bool CanFinalizeProcurementResult { get; set; }
    }

    public class ProcurementFinalResultItemViewModel
    {
        public int PurchaseRequestItemId { get; set; }
        public int LineNo { get; set; }
        public string Description { get; set; } = string.Empty;
        public int RoundNo { get; set; }
        public string InquiryNo { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public string Unit { get; set; } = string.Empty;
        public decimal RecommendedUnitPrice { get; set; }
        public decimal RecommendedAmount { get; set; }
    }

    public class ProcurementQuotationComparisonHistoryItemViewModel
    {
        public int InquiryId { get; set; }
        public string InquiryNo { get; set; } = string.Empty;
        public int RoundNo { get; set; }
        public string InquiryStatus { get; set; } = string.Empty;
        public string InquiryStatusDisplayName { get; set; } = string.Empty;
        public DateTime InquiryDate { get; set; }
        public int VendorCount { get; set; }
        public int SubmittedVendorCount { get; set; }
        public int ItemCount { get; set; }
        public int SelectedItemCount { get; set; }
        public decimal RecommendedSubtotalAmount { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string DecisionSummary { get; set; } = string.Empty;
        public string RecommendationStatus { get; set; } = string.Empty;
        public string RecommendationStatusDisplayName { get; set; } = string.Empty;
        public bool IsLatest { get; set; }
    }

    public class ProcurementQuotationComparisonViewModel
    {
        public int ProcurementCaseId { get; set; }
        public string ProcurementNo { get; set; } = string.Empty;
        public string PurchaseRequestNo { get; set; } = string.Empty;
        public int InquiryId { get; set; }
        public string InquiryNo { get; set; } = string.Empty;
        public int RoundNo { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string InquiryStatus { get; set; } = string.Empty;
        public string ProcurementCaseStatus { get; set; } = string.Empty;
        public bool CanCompleteComparison { get; set; }
        public bool CanFinalizeComparison { get; set; }
        public bool CanCreateNextRound { get; set; }
        public int TotalPurchaseRequestItemCount { get; set; }
        public int ResolvedPurchaseRequestItemCount { get; set; }
        public int OutstandingPurchaseRequestItemCount => Math.Max(0, TotalPurchaseRequestItemCount - ResolvedPurchaseRequestItemCount);
        public bool AllPurchaseRequestItemsResolved => TotalPurchaseRequestItemCount > 0 && OutstandingPurchaseRequestItemCount == 0;
        public bool IsComparisonCompleted => string.Equals(InquiryStatus, GTec.Application.Procurement.PR.ProcurementInquiryStatusCodes.ComparisonCompleted, StringComparison.OrdinalIgnoreCase);
        public List<ProcurementQuotationComparisonVendorViewModel> Vendors { get; set; } = new();
        public List<ProcurementQuotationComparisonItemViewModel> Items { get; set; } = new();
        public int SubmittedVendorCount => Vendors.FindAll(x => x.IsSubmitted).Count;
        public bool CanEditRecommendation { get; set; }
        public string SelectionReason { get; set; } = string.Empty;
        public string ProcurementComment { get; set; } = string.Empty;
        public decimal RecommendedSubtotalAmount { get; set; }
        public int? RecommendationId { get; set; }
        public string RecommendationStatus { get; set; } = string.Empty;
        public string RecommendationStatusDisplayName { get; set; } = "尚未建立";
        public DateTime? PaperSubmittedAt { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public DateTime? ReturnedAt { get; set; }
        public string ReturnReason { get; set; } = string.Empty;
        public bool CanSubmitPaperApproval { get; set; }
        public bool CanCompletePaperApproval { get; set; }
        public bool CanReturnPaperApproval { get; set; }
        public bool RecommendationSelectionComplete { get; set; }
    }

    public class ProcurementQuotationComparisonVendorViewModel
    {
        public int InquiryVendorId { get; set; }
        public int? QuotationId { get; set; }
        public string VendorCode { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public string QuotationStatus { get; set; } = string.Empty;
        public string QuotationStatusDisplayName { get; set; } = string.Empty;
        public string QuotationNo { get; set; } = string.Empty;
        public string CurrencyCode { get; set; } = string.Empty;
        public decimal? SubtotalAmount { get; set; }
        public decimal? DiscountAmount { get; set; }
        public decimal? FreightAmount { get; set; }
        public decimal? TaxAmount { get; set; }
        public decimal? TotalAmount { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public int? LeadTimeDays { get; set; }
        public DateTime? ValidUntilDate { get; set; }
        public string PaymentTerm { get; set; } = string.Empty;
        public string DeliveryTerm { get; set; } = string.Empty;
        public string WarrantyTerm { get; set; } = string.Empty;
        public bool IsSubmitted { get; set; }
        public bool IsLowestTotal { get; set; }
        public decimal? TotalDifference { get; set; }
        public decimal? UntaxedTotalAmount { get; set; }
        public bool IsLowestUntaxedTotal { get; set; }
        public decimal? UntaxedTotalDifference { get; set; }
    }

    public class ProcurementQuotationComparisonItemViewModel
    {
        public int InquiryItemId { get; set; }
        public int LineNo { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Spec { get; set; } = string.Empty;
        public decimal RequiredQuantity { get; set; }
        public string Unit { get; set; } = string.Empty;
        public List<ProcurementQuotationComparisonCellViewModel> Quotations { get; set; } = new();
        public int? SelectedQuotationItemId { get; set; }
        public decimal AllocatedQuantity => Quotations.Sum(x => x.AwardQuantity);
        public decimal RemainingQuantity => Math.Max(0m, RequiredQuantity - AllocatedQuantity);
        public string ItemReason { get; set; } = string.Empty;
    }

    public class ProcurementQuotationComparisonCellViewModel
    {
        public int InquiryVendorId { get; set; }
        public int? QuotationId { get; set; }
        public int? QuotationItemId { get; set; }
        public decimal? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal? DiscountAmount { get; set; }
        public decimal? LineAmount { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public string BrandModel { get; set; } = string.Empty;
        public bool IsSubmitted { get; set; }
        public bool IsComplete { get; set; }
        public bool IsLowestPrice { get; set; }
        public decimal AwardQuantity { get; set; }
        public decimal AwardAmount { get; set; }
        public decimal? PriceDifference { get; set; }
        public decimal? DifferenceRate { get; set; }
    }

    public class SaveProcurementRecommendationViewModel
    {
        public int InquiryId { get; set; }
        public string SelectionReason { get; set; } = string.Empty;
        public string ProcurementComment { get; set; } = string.Empty;
        public List<SaveProcurementRecommendationItemViewModel> Items { get; set; } = new();
    }

    public class SaveProcurementRecommendationItemViewModel
    {
        public int InquiryItemId { get; set; }
        public string ItemReason { get; set; } = string.Empty;
        public List<SaveProcurementRecommendationAllocationViewModel> Allocations { get; set; } = new();
    }

    public class SaveProcurementRecommendationAllocationViewModel
    {
        public int QuotationItemId { get; set; }
        public decimal Quantity { get; set; }
    }
}

namespace GTec.Procurix.Web.Areas.Procurement.Models
{
    public class ProcurementCaseRecommendationViewModel
    {
        public ProcurementInquiryCaseViewModel Case { get; set; } = new();
        public List<ProcurementFinalResultItemViewModel> FinalResultItems { get; set; } = new();
        public decimal RecommendedSubtotalAmount { get; set; }
        public string CurrencyCode { get; set; } = "TWD";
        public string Status { get; set; } = string.Empty;
        public string StatusDisplayName { get; set; } = "尚未建立";
        public string RecommendationSummary { get; set; } = string.Empty;
        public string ProcurementComment { get; set; } = string.Empty;
        public DateTime? PaperSubmittedAt { get; set; }
        public DateTime? ReturnedAt { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string ReturnReason { get; set; } = string.Empty;
        public bool CanEdit { get; set; }
        public bool CanSubmitPaperApproval { get; set; }
        public bool CanReturnPaperApproval { get; set; }
        public bool CanCompletePaperApproval { get; set; }
    }

    public class SaveProcurementCaseRecommendationViewModel
    {
        public int ProcurementCaseId { get; set; }
        public string RecommendationSummary { get; set; } = string.Empty;
        public string ProcurementComment { get; set; } = string.Empty;
    }
}
