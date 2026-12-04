using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Procurement.Models
{
    public class ProcurementVendorQuotationContextViewModel
    {
        public int ProcurementCaseId { get; set; }
        public string ProcurementNo { get; set; } = string.Empty;
        public int InquiryId { get; set; }
        public string InquiryNo { get; set; } = string.Empty;
        public int InquiryVendorId { get; set; }
        public string InquiryStatus { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public string? VendorCode { get; set; }
        public string? ContactPerson { get; set; }
        public string? ContactPhone { get; set; }
        public string? ContactEmail { get; set; }
        public bool CanProcess { get; set; }
    }

    public class ProcurementVendorQuotationItemEditViewModel
    {
        public int ProcurementInquiryItemId { get; set; }
        public int LineNo { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? Spec { get; set; }
        public string? Unit { get; set; }

        [Range(typeof(decimal), "0.0001", "99999999999999", ErrorMessage = "報價數量必須大於 0。")]
        public decimal Quantity { get; set; }

        [Range(typeof(decimal), "0.0001", "99999999999999", ErrorMessage = "未稅單價必須大於 0。")]
        public decimal UnitPrice { get; set; }

        [Range(typeof(decimal), "0", "99999999999999", ErrorMessage = "折讓不得小於 0。")]
        public decimal DiscountAmount { get; set; }

        [DataType(DataType.Date)]
        public DateTime? ExpectedDeliveryDate { get; set; }

        [StringLength(500)]
        public string? BrandModel { get; set; }

        [StringLength(1000)]
        public string? Remark { get; set; }

        public decimal LineAmount => Math.Round((Quantity * UnitPrice) - DiscountAmount, 2, MidpointRounding.AwayFromZero);
    }

    public class ProcurementVendorQuotationEditViewModel
    {
        public int Id { get; set; }
        public int ProcurementInquiryVendorId { get; set; }
        public string? QuotationNo { get; set; }

        [Required(ErrorMessage = "請輸入報價日期。")]
        [DataType(DataType.Date)]
        public DateTime QuotationDate { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "請輸入報價有效期限。")]
        [DataType(DataType.Date)]
        public DateTime? ValidUntilDate { get; set; }

        [Required(ErrorMessage = "請輸入幣別。")]
        [StringLength(10)]
        public string CurrencyCode { get; set; } = "TWD";

        [Range(typeof(decimal), "0", "1", ErrorMessage = "稅率必須介於 0 與 1 之間。")]
        public decimal TaxRate { get; set; } = 0.05m;

        [Range(typeof(decimal), "0", "99999999999999", ErrorMessage = "整單折讓不得小於 0。")]
        public decimal DiscountAmount { get; set; }

        [Range(typeof(decimal), "0", "99999999999999", ErrorMessage = "運費不得小於 0。")]
        public decimal FreightAmount { get; set; }

        [DataType(DataType.Date)]
        public DateTime? ExpectedDeliveryDate { get; set; }

        [Range(0, 36500, ErrorMessage = "交期天數不正確。")]
        public int? LeadTimeDays { get; set; }

        [Required(ErrorMessage = "請選擇付款條件。")]
        [StringLength(50)]
        public string? PaymentTermCode { get; set; }

        [StringLength(500)]
        public string? PaymentTermText { get; set; }

        [Required(ErrorMessage = "請選擇交貨條件。")]
        [StringLength(50)]
        public string? DeliveryTermCode { get; set; }

        [StringLength(500)]
        public string? DeliveryTermText { get; set; }

        [Required(ErrorMessage = "請選擇保固條件。")]
        [StringLength(50)]
        public string? WarrantyTermCode { get; set; }

        [StringLength(500)]
        public string? WarrantyText { get; set; }

        [StringLength(2000)]
        public string? VendorRemark { get; set; }

        [StringLength(2000)]
        public string? InternalRemark { get; set; }

        public ProcurementVendorQuotationContextViewModel Context { get; set; } = new();
        public List<ProcurementVendorQuotationItemEditViewModel> Items { get; set; } = new();
        public List<ProcurementVendorQuotationAttachmentViewModel> ExistingAttachments { get; set; } = new();
        public bool IsEdit => Id > 0;
    }

    public class ProcurementVendorQuotationAttachmentViewModel
    {
        public int Id { get; set; }
        public int FileMasterId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public long FileSizeBytes { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ProcurementVendorQuotationDetailsViewModel : ProcurementVendorQuotationEditViewModel
    {
        public string Status { get; set; } = string.Empty;
        public string StatusDisplayName { get; set; } = string.Empty;
        public decimal SubtotalAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string? CreatedByName { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedByName { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? SubmittedByName { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public bool CanEdit { get; set; }
        public bool CanSubmit { get; set; }
        public bool CanUpload { get; set; }
        public List<ProcurementVendorQuotationAttachmentViewModel> Attachments { get; set; } = new();
    }
}
