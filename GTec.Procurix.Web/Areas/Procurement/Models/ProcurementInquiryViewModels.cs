using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Procurement.Models
{
    public class ProcurementInquiryCaseViewModel
    {
        public int ProcurementCaseId { get; set; }
        public string ProcurementNo { get; set; } = string.Empty;
        public int PurchaseRequestId { get; set; }
        public string PurchaseRequestNo { get; set; } = string.Empty;
        public string? ProjectNo { get; set; }
        public string? ProjectName { get; set; }
        public string? BuyerName { get; set; }
        public string CaseStatus { get; set; } = string.Empty;
        public string CaseStatusDisplayName { get; set; } = string.Empty;
        public bool CanProcess { get; set; }
    }

    public class ProcurementInquiryListItemViewModel
    {
        public int Id { get; set; }
        public string InquiryNo { get; set; } = string.Empty;
        public int RoundNo { get; set; }
        public string Status { get; set; } = string.Empty;
        public string StatusDisplayName { get; set; } = string.Empty;
        public DateTime InquiryDate { get; set; }
        public DateTime? QuoteDueDate { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string TaxModeCode { get; set; } = string.Empty;
        public string TaxModeDisplayName { get; set; } = string.Empty;
        public string? Subject { get; set; }
        public int VendorCount { get; set; }
        public int ItemCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool CanDeleteDraft { get; set; }
    }

    public class ProcurementInquiryIndexViewModel
    {
        public ProcurementInquiryCaseViewModel Case { get; set; } = new();
        public List<ProcurementInquiryListItemViewModel> Items { get; set; } = new();
    }

    public class ProcurementInquiryVendorOptionViewModel
    {
        public int VendorId { get; set; }
        public string? VendorCode { get; set; }
        public string VendorName { get; set; } = string.Empty;
        public string? ShortName { get; set; }
        public int? ContactId { get; set; }
        public string? ContactPerson { get; set; }
        public string? ContactPhone { get; set; }
        public string? ContactEmail { get; set; }
        public bool IsSuggested { get; set; }
        public string? SuggestedRemark { get; set; }
    }

    public class ProcurementInquiryItemOptionViewModel
    {
        public int PurchaseRequestItemId { get; set; }
        public int LineNo { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? Spec { get; set; }
        public decimal Quantity { get; set; }
        public string? Unit { get; set; }
        public DateTime? RequiredDate { get; set; }
        public string? DeliveryLocation { get; set; }
        public string? Remark { get; set; }
        public bool IsProcurementDecided { get; set; }
    }

    public class ProcurementInquiryEditViewModel
    {
        public int Id { get; set; }
        public int ProcurementCaseId { get; set; }
        public string? InquiryNo { get; set; }
        public int RoundNo { get; set; }

        [Required(ErrorMessage = "請輸入詢價日期。")]
        [DataType(DataType.Date)]
        public DateTime InquiryDate { get; set; } = DateTime.Today;

        [DataType(DataType.Date)]
        public DateTime? QuoteDueDate { get; set; }

        [Required(ErrorMessage = "請選擇幣別。")]
        [StringLength(10)]
        public string CurrencyCode { get; set; } = "TWD";

        [Required(ErrorMessage = "請選擇稅別。")]
        [StringLength(20)]
        public string TaxModeCode { get; set; } = "EXCLUSIVE";

        [StringLength(200)]
        public string? Subject { get; set; }

        [StringLength(2000)]
        public string? Description { get; set; }

        [StringLength(1000)]
        public string? Remark { get; set; }

        public List<int> SelectedVendorIds { get; set; } = new();
        public List<int> SelectedItemIds { get; set; } = new();
        public ProcurementInquiryCaseViewModel Case { get; set; } = new();
        public List<ProcurementInquiryVendorOptionViewModel> VendorOptions { get; set; } = new();
        public List<ProcurementInquiryItemOptionViewModel> ItemOptions { get; set; } = new();
        public bool IsEdit => Id > 0;
    }

    public class ProcurementInquiryVendorViewModel
    {
        public int Id { get; set; }
        public int VendorId { get; set; }
        public string? VendorCode { get; set; }
        public string VendorName { get; set; } = string.Empty;
        public string? ShortName { get; set; }
        public string? ContactPerson { get; set; }
        public string? ContactPhone { get; set; }
        public string? ContactEmail { get; set; }
        public int? QuotationId { get; set; }
        public string? QuotationNo { get; set; }
        public string QuotationStatus { get; set; } = string.Empty;
        public string QuotationStatusDisplayName { get; set; } = "尚未報價";
        public decimal? QuotationTotalAmount { get; set; }
        public DateTime? QuotationSubmittedAt { get; set; }
        public bool CanCreateQuotation { get; set; }
    }

    public class ProcurementInquiryItemViewModel
    {
        public int Id { get; set; }
        public int LineNo { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? Spec { get; set; }
        public decimal Quantity { get; set; }
        public string? Unit { get; set; }
        public DateTime? RequiredDate { get; set; }
        public string? DeliveryLocation { get; set; }
        public string? Remark { get; set; }
    }

    public class ProcurementInquiryDetailsViewModel : ProcurementInquiryListItemViewModel
    {
        public ProcurementInquiryCaseViewModel Case { get; set; } = new();
        public string? Description { get; set; }
        public string? Remark { get; set; }
        public string? CreatedByName { get; set; }
        public string? UpdatedByName { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public bool CanEdit { get; set; }
        public bool CanIssue { get; set; }
        public List<ProcurementInquiryVendorViewModel> Vendors { get; set; } = new();
        public List<ProcurementInquiryItemViewModel> InquiryItems { get; set; } = new();
    }
}
