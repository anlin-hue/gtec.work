using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

namespace GTec.Application.Procurement.PR.Dtos
{
    /// <summary>
    /// 採購申請單建立 / 編輯用 ViewModel (表頭 + 表身)。
    /// </summary>
    public class PurchaseRequestCreateDto : IValidatableObject
    {
        /// <summary>系統選取的專案 Id；手動輸入或部門歸帳時可空。</summary>
        public int? ProjectId { get; set; }

        /// <summary>費用歸屬類型：PROJECT / COST_CENTER。</summary>
        [Required(ErrorMessage = "請選擇歸帳類型。")]
        [StringLength(20)]
        public string? AccountingTypeCode { get; set; }

        /// <summary>費用歸屬來源；目前固定為 SELECTED，保留欄位供既有資料相容。</summary>
        [StringLength(20)]
        public string? AccountingSourceCode { get; set; }

        /// <summary>
        /// 成本中心選取 Id。組織表定案前暫對應 cmn.CodeList(CodeType=COST_CENTER).Id；
        /// 不寫入 PurchaseRequest.AccountingDepartmentId，正式組織表完成後再切回 Department.Id。
        /// </summary>
        public int? AccountingDepartmentId { get; set; }

        /// <summary>專案編號或成本中心代碼。</summary>
        [StringLength(100)]
        public string? AccountingCode { get; set; }

        /// <summary>專案名稱或部門名稱。</summary>
        [StringLength(300)]
        public string? AccountingName { get; set; }

        /// <summary>
        /// 部門代碼（選填）。
        /// </summary>
        [Required(ErrorMessage = "請選擇請購單位。")]
        public int? DepartmentId { get; set; }

        /// <summary>
        /// 申請日期。
        /// </summary>
        [Required(ErrorMessage = "請選擇填單日。")]
        [DataType(DataType.Date)]
        public DateTime RequestDate { get; set; } = DateTime.Today;

        /// <summary>
        /// 彙總需求日（整張單據）。
        /// </summary>
        [Required(ErrorMessage = "請選擇需求日期。")]
        [DataType(DataType.Date)]
        public DateTime? RequiredDate { get; set; }

        [Required(ErrorMessage = "請選擇交貨地點。")]
        [StringLength(50)]
        public string? DeliveryLocationCode { get; set; }

        [StringLength(300)]
        public string? DeliveryLocation { get; set; }

        /// <summary>
        /// 幣別。
        /// </summary>
        [Required(ErrorMessage = "請選擇幣別。")]
        [StringLength(10)]
        public string? CurrencyCode { get; set; } = "TWD";

        /// <summary>
        /// 優先順序。
        /// </summary>
        [Required(ErrorMessage = "請選擇採購類別。")]
        [StringLength(50)]
        public string RequestCategoryCode { get; set; } = "OTHER";

        [Range(typeof(decimal), "0", "99999999999999", ErrorMessage = "預算金額不可小於 0。")]
        public decimal? BudgetAmount { get; set; }

        public string? Priority { get; set; }

        /// <summary>
        /// 申請說明。
        /// </summary>
        [StringLength(1000)]
        public string? Description { get; set; }

        /// <summary>
        /// 備註。
        /// </summary>
        [StringLength(1000)]
        public string? Remark { get; set; }

        /// <summary>
        /// 採購明細列。
        /// </summary>
        public List<PurchaseRequestCreateItemDto> Items { get; set; } = new List<PurchaseRequestCreateItemDto>();

        /// <summary>建議廠商，最多三筆。</summary>
        public List<PurchaseRequestSuggestedVendorInputDto> SuggestedVendors { get; set; } = new();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var accountingType = AccountingTypeCode?.Trim().ToUpperInvariant();
            if (accountingType == "PROJECT" && !ProjectId.HasValue)
            {
                yield return new ValidationResult("請選擇費用歸屬專案。", new[] { nameof(ProjectId) });
            }
            else if (accountingType == "COST_CENTER" && !AccountingDepartmentId.HasValue)
            {
                yield return new ValidationResult("請選擇成本中心。", new[] { nameof(AccountingDepartmentId) });
            }
            else if (!string.IsNullOrWhiteSpace(accountingType)
                && accountingType != "PROJECT"
                && accountingType != "COST_CENTER")
            {
                yield return new ValidationResult("歸帳類型不正確，請重新選擇。", new[] { nameof(AccountingTypeCode) });
            }

            if (RequestDate == default)
            {
                yield return new ValidationResult("請選擇填單日。", new[] { nameof(RequestDate) });
            }

            if (RequiredDate.HasValue && RequestDate != default && RequiredDate.Value.Date < RequestDate.Date)
            {
                yield return new ValidationResult("需求日期不可早於填單日。", new[] { nameof(RequiredDate) });
            }

            var vendors = (SuggestedVendors ?? new List<PurchaseRequestSuggestedVendorInputDto>())
                .Where(x => x?.VendorId is > 0)
                .ToList();
            if (vendors.Count > 3)
            {
                yield return new ValidationResult("建議廠商最多只能加入三筆。", new[] { nameof(SuggestedVendors) });
            }

            if (vendors.Select(x => x.VendorId!.Value).Distinct().Count() != vendors.Count)
            {
                yield return new ValidationResult("建議廠商不可重複。", new[] { nameof(SuggestedVendors) });
            }
        }
    }

    public class PurchaseRequestSuggestedVendorInputDto
    {
        public int? Id { get; set; }
        public int? VendorId { get; set; }
        [StringLength(200)] public string? VendorNameSnapshot { get; set; }
        [StringLength(100)] public string? VendorShortNameSnapshot { get; set; }
        [StringLength(100)] public string? ContactPerson { get; set; }
        [StringLength(100)] public string? ContactPhone { get; set; }
        public decimal? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public decimal? Amount { get; set; }
        [StringLength(1000)] public string? Remark { get; set; }
        public bool IsPreferred { get; set; }
        public int SortOrder { get; set; }
    }

    /// <summary>
    /// 建立 / 編輯用的明細 DTO。
    /// </summary>
    public class PurchaseRequestCreateItemDto
    {
        public int? Id { get; set; }

        /// <summary>EXISTING：既有 SKU；MANUAL：臨時品項。</summary>
        [StringLength(20)]
        public string ItemSourceCode { get; set; } = "MANUAL";

        /// <summary>
        /// 項次 (10,20,30...)，非必填。
        /// </summary>
        public int? LineNo { get; set; }

        /// <summary>
        /// 物料 Id，可空。
        /// </summary>
        public int? ProductSkuId { get; set; }

        /// <summary>
        /// 品名 / 說明。
        /// </summary>
        [StringLength(500)]
        public string? Description { get; set; }

        /// <summary>
        /// 規格。
        /// </summary>
        [StringLength(500)]
        public string? Spec { get; set; }

        /// <summary>
        /// 單位。
        /// </summary>
        public int? UnitId { get; set; }

        [StringLength(50)]
        public string? Unit { get; set; }

        /// <summary>
        /// 數量，可為 null，後續在程式邏輯中檢查。
        /// </summary>
        [Range(typeof(decimal), "0.0001", "99999999999999", ErrorMessage = "數量必須大於 0。")]
        public decimal? Quantity { get; set; }

        /// <summary>
        /// 單價，可為 null。
        /// </summary>
        [Range(typeof(decimal), "0", "99999999999999", ErrorMessage = "預估單價不可小於 0。")]
        public decimal? UnitPrice { get; set; }

        /// <summary>
        /// 金額 (Quantity * UnitPrice)，由服務端重新計算。
        /// </summary>
        public decimal? Amount { get; set; }

        [Range(typeof(decimal), "0", "99999999999999", ErrorMessage = "預算金額不可小於 0。")]
        public decimal? BudgetAmount { get; set; }

        /// <summary>
        /// 行項目需求日。
        /// </summary>
        [DataType(DataType.Date)]
        public DateTime? RequiredDate { get; set; }

        [StringLength(50)]
        public string? DeliveryLocationCode { get; set; }

        [StringLength(300)]
        public string? DeliveryLocation { get; set; }

        /// <summary>
        /// 備註。
        /// </summary>
        [StringLength(500)]
        public string? Remark { get; set; }
    }
}
