using System;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectContractBillingEditDto
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "缺少合約識別碼")]
        [Display(Name = "所屬合約")]
        public int ProjectContractId { get; set; }

        [Required(ErrorMessage = "請輸入請款編號")]
        [StringLength(50)]
        [Display(Name = "請款編號")]
        public string BillingNo { get; set; } = string.Empty;

        [Display(Name = "請款日期")]
        public DateTime? BillingDate { get; set; }

        [Display(Name = "請款期別")]
        [Range(0, int.MaxValue, ErrorMessage = "請款期別不可小於 0")]
        public int? BillingPeriodNo { get; set; }

        [Required(ErrorMessage = "請輸入請款名稱")]
        [StringLength(200)]
        [Display(Name = "請款名稱")]
        public string BillingName { get; set; } = string.Empty;

        [Required(ErrorMessage = "請輸入請款金額")]
        [Range(0, 999999999999.99, ErrorMessage = "請款金額不可小於 0")]
        [Display(Name = "請款金額")]
        public decimal BillingAmount { get; set; }

        [Range(0, 999999999999.99, ErrorMessage = "稅額不可小於 0")]
        [Display(Name = "稅額")]
        public decimal? TaxAmount { get; set; }

        [Range(0, 999999999999.99, ErrorMessage = "含稅總額不可小於 0")]
        [Display(Name = "含稅總額")]
        public decimal? TotalAmount { get; set; }

        [StringLength(100)]
        [Display(Name = "發票號碼")]
        public string? InvoiceNo { get; set; }

        [Display(Name = "發票日期")]
        public DateTime? InvoiceDate { get; set; }

        [Range(0, 999999999999.99, ErrorMessage = "發票金額不可小於 0")]
        [Display(Name = "發票金額")]
        public decimal? InvoiceAmount { get; set; }

        [Range(0, 999999999999.99, ErrorMessage = "保留款不可小於 0")]
        [Display(Name = "保留款")]
        public decimal? RetentionAmount { get; set; }

        [Required(ErrorMessage = "請選擇請款狀態")]
        [StringLength(50)]
        [Display(Name = "請款狀態")]
        public string BillingStatusCode { get; set; } = string.Empty;

        [Display(Name = "預計收款日")]
        public DateTime? ExpectedPaymentDate { get; set; }

        [Display(Name = "實際收款日")]
        public DateTime? ActualPaymentDate { get; set; }

        [Display(Name = "下次計價日")]
        public DateTime? NextBillingDate { get; set; }

        [StringLength(1000)]
        [Display(Name = "說明")]
        public string? Description { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
