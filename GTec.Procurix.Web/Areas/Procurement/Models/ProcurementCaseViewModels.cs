using System;
using System.Collections.Generic;

namespace GTec.Procurix.Web.Areas.Procurement.Models
{
    public class ProcurementCaseListItemViewModel
    {
        public int Id { get; set; }
        public string ProcurementNo { get; set; } = string.Empty;
        public string PurchaseRequestNo { get; set; } = string.Empty;
        public int PurchaseRequestId { get; set; }
        public string? ProjectNo { get; set; }
        public string? ProjectName { get; set; }
        public string? RequesterName { get; set; }
        public string? BuyerName { get; set; }
        public decimal? TotalAmount { get; set; }
        public string? CurrencyCode { get; set; }
        public string Status { get; set; } = string.Empty;
        public string StatusDisplayName { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public string? ResultType { get; set; }
        public string ResultTypeDisplayName { get; set; } = string.Empty;
    }

    public class ProcurementCaseItemViewModel
    {
        public int LineNo { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? Spec { get; set; }
        public decimal Quantity { get; set; }
        public string? Unit { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal? Amount { get; set; }
        public DateTime? RequiredDate { get; set; }
        public string? DeliveryLocation { get; set; }
    }

    public class ProcurementCasePurchaseOrderViewModel
    {
        public int Id { get; set; }
        public string PONo { get; set; } = string.Empty;
        public int VendorId { get; set; }
        public string VendorName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string StatusDisplayName { get; set; } = string.Empty;
        public string? CurrencyCode { get; set; }
        public decimal? TotalAmount { get; set; }
        public DateTime OrderDate { get; set; }
        public DateTime? ExpectedDate { get; set; }
        public DateTime? OrderedAt { get; set; }
        public DateTime? PartialReceivedAt { get; set; }
        public DateTime? ReceivedAt { get; set; }
        public DateTime? AcceptedAt { get; set; }
        public int ItemCount { get; set; }
        public bool CanSubmitApproval { get; set; }
        public bool CanApprove { get; set; }
        public bool CanMarkOrdered { get; set; }
        public bool CanConvertToContract { get; set; }
        public int? ProjectContractId { get; set; }
        public string? ProjectContractStatusCode { get; set; }
        public bool CanCancelContractConversion { get; set; }
        public bool CanReceive { get; set; }
        public bool CanAccept { get; set; }
        public int? LatestReceiptId { get; set; }
        public int? LatestPaymentRequestId { get; set; }
        public string? LatestPaymentRequestStatus { get; set; }
        public bool CanCreatePaymentRequest { get; set; }
        public List<ProcurementCasePurchaseOrderReceiptHistoryViewModel> ReceiptHistory { get; set; } = new();
    }

    public class ProcurementCasePurchaseOrderReceiptHistoryViewModel
    {
        public int ReceiptId { get; set; }
        public string ReceiptNo { get; set; } = string.Empty;
        public DateTime ReceiptDate { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedByName { get; set; }
        public string? Remark { get; set; }
        public List<ProcurementCasePurchaseOrderReceiptHistoryLineViewModel> Items { get; set; } = new();
    }

    public class ProcurementCasePurchaseOrderReceiptHistoryLineViewModel
    {
        public int ReceiptId { get; set; }
        public int LineNo { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? Unit { get; set; }
        public decimal Quantity { get; set; }
    }

    public class PurchaseOrderReceiptItemInputViewModel
    {
        public int PurchaseOrderItemId { get; set; }
        public int LineNo { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? Spec { get; set; }
        public string? Unit { get; set; }
        public decimal OrderedQuantity { get; set; }
        public decimal CurrentReceivedQuantity { get; set; }
        public decimal RemainingQuantity { get; set; }
        public decimal ThisReceiptQuantity { get; set; }
    }

    public class PurchaseOrderReceiptHistoryItemViewModel
    {
        public int ReceiptId { get; set; }
        public string ReceiptNo { get; set; } = string.Empty;
        public DateTime ReceiptDate { get; set; }
        public int LineNo { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? Unit { get; set; }
        public decimal Quantity { get; set; }
        public string? CreatedByName { get; set; }
        public string? Remark { get; set; }
    }

    public class PurchaseOrderReceiptUpdateViewModel
    {
        public int ProcurementCaseId { get; set; }
        public int PurchaseOrderId { get; set; }
        public string PONo { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public DateTime ReceiptDate { get; set; } = DateTime.Today;
        public string? Remark { get; set; }
        public List<PurchaseOrderReceiptItemInputViewModel> Items { get; set; } = new();
        public List<PurchaseOrderReceiptHistoryItemViewModel> ReceiptHistory { get; set; } = new();
    }

    public class ProcurementCaseSubcontractOptionViewModel
    {
        public int Id { get; set; }
        public string ContractNo { get; set; } = string.Empty;
        public string ContractName { get; set; } = string.Empty;
    }

    public class ProcurementCaseHistoryItemViewModel
    {
        public int Id { get; set; }
        public string? OldStatus { get; set; }
        public string? NewStatus { get; set; }
        public string? Action { get; set; }
        public string? StepName { get; set; }
        public string? ChangedByName { get; set; }
        public DateTime ChangedAt { get; set; }
        public string? Remark { get; set; }
    }

    public class ProcurementCaseDetailsViewModel : ProcurementCaseListItemViewModel
    {
        public int? ProjectId { get; set; }
        public DateTime RequestDate { get; set; }
        public DateTime? RequiredDate { get; set; }
        public string? Priority { get; set; }
        public string? AccountingTypeCode { get; set; }
        public string? AccountingCode { get; set; }
        public string? AccountingName { get; set; }
        public string? DeliveryLocation { get; set; }
        public string? RequestDescription { get; set; }
        public string? RequestRemark { get; set; }
        public int? ProjectContractId { get; set; }
        public bool CanProcess { get; set; }
        public bool CanCreatePurchaseOrders { get; set; }
        public bool CanSubmitPurchaseOrderApproval { get; set; }
        public bool CanCompletePurchaseOrderApproval { get; set; }
        public bool CanConvertToProjectContract { get; set; }
        public bool CanStartSubcontract { get; set; }
        public bool CanLinkSubcontract { get; set; }
        public bool CanCompleteCase { get; set; }
        public int ActivePurchaseOrderCount { get; set; }
        public int PaymentApplicablePurchaseOrderCount { get; set; }
        public int PaymentRequestedPurchaseOrderCount { get; set; }
        public int PaymentSentToFinancePurchaseOrderCount { get; set; }
        public int PaymentPaidPurchaseOrderCount { get; set; }
        public bool CanCreateSubcontractValuation { get; set; }
        public bool HasSubcontractValuation { get; set; }
        public string? ProjectContractStatusCode { get; set; }
        public int InquiryCount { get; set; }
        public int? LatestInquiryId { get; set; }
        public string LatestInquiryStatus { get; set; } = string.Empty;
        public bool RecommendationSelectionComplete { get; set; }
        public List<ProcurementCaseItemViewModel> Items { get; set; } = new();
        public List<ProcurementCasePurchaseOrderViewModel> PurchaseOrders { get; set; } = new();
        public List<ProcurementCaseSubcontractOptionViewModel> SubcontractOptions { get; set; } = new();
        public List<ProcurementCaseHistoryItemViewModel> History { get; set; } = new();
    }
    public class PurchaseOrderReceiptReportItemViewModel
    {
        public int LineNo { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? Spec { get; set; }
        public string? Unit { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Amount { get; set; }
    }

    public class PurchaseOrderReceiptReportViewModel
    {
        public int ProcurementCaseId { get; set; }
        public int ReceiptId { get; set; }
        public string ReceiptNo { get; set; } = string.Empty;
        public string PONo { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public DateTime ReceiptDate { get; set; }
        public string? Remark { get; set; }
        public string? CurrencyCode { get; set; }
        public List<PurchaseOrderReceiptReportItemViewModel> Items { get; set; } = new();
    }

    public class PurchasePaymentRequestReportViewModel
    {
        public int ProcurementCaseId { get; set; }
        public int PaymentRequestId { get; set; }
        public string RequestNo { get; set; } = string.Empty;
        public DateTime RequestDate { get; set; }
        public string PONo { get; set; } = string.Empty;
        public string ReceiptNo { get; set; } = string.Empty;
        public string VendorName { get; set; } = string.Empty;
        public string? CurrencyCode { get; set; }
        public decimal Amount { get; set; }
        public string? Remark { get; set; }
        public string? DepartmentProjectText { get; set; }
        public string? PaymentTarget { get; set; }
        public string? PaymentTerms { get; set; }
        public string Status { get; set; } = string.Empty;
        public string StatusDisplayName { get; set; } = string.Empty;
        public bool CanSubmitPaperApproval { get; set; }
        public bool CanMarkSentToFinance { get; set; }
        public bool CanMarkPaid { get; set; }
        public List<PurchaseOrderReceiptReportItemViewModel> Items { get; set; } = new();
        public List<ProcurementCaseHistoryItemViewModel> History { get; set; } = new();
    }

}
