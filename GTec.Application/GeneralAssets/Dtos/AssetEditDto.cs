using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetEditDto : IValidatableObject
    {
        public bool AutoNumber { get; set; }
        public int? Id { get; set; }

        [Display(Name = "財產編號")]
        [StringLength(50, ErrorMessage = "財產編號不可超過 50 字。")]
        public string? AssetNo { get; set; }

        [Display(Name = "資產名稱")]
        [Required(ErrorMessage = "請輸入資產名稱。")]
        [StringLength(200, ErrorMessage = "資產名稱不可超過 200 字。")]
        public string? AssetName { get; set; }

        [Display(Name = "電腦名稱")]
        [StringLength(100, ErrorMessage = "電腦名稱不可超過 100 字。")]
        public string? ComputerName { get; set; }

        [Display(Name = "資產群組")]
        public int? AssetCategoryGroupId { get; set; }

        [Display(Name = "資產類別")]
        [Required(ErrorMessage = "請選擇資產類別。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇資產類別。")]
        public int? AssetCategoryId { get; set; }

        [Display(Name = "資產狀態")]
        [Required(ErrorMessage = "請選擇資產狀態。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇資產狀態。")]
        public int? AssetStatusId { get; set; }

        [Display(Name = "所在地點")]
        public int? AssetLocationId { get; set; }

        [Display(Name = "所屬公司")]
        [Required(ErrorMessage = "請選擇所屬公司。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇所屬公司。")]
        public int? CompanyId { get; set; }

        [Display(Name = "專案編號")]
        public int? ProjectId { get; set; }

        [Display(Name = "保管部門")]
        public int? DepartmentId { get; set; }

        [Display(Name = "使用人")]
        public int? AssignedEmployeeId { get; set; }

        [Display(Name = "購買廠商")]
        public int? VendorId { get; set; }

        [Display(Name = "廠牌")]
        [StringLength(100, ErrorMessage = "廠牌不可超過 100 字。")]
        public string? Brand { get; set; }

        [Display(Name = "型號")]
        [StringLength(150, ErrorMessage = "型號不可超過 150 字。")]
        public string? Model { get; set; }

        [Display(Name = "設備序號")]
        [StringLength(150, ErrorMessage = "設備序號不可超過 150 字。")]
        public string? SerialNo { get; set; }

        [Display(Name = "發票號碼")]
        [StringLength(100, ErrorMessage = "發票號碼不可超過 100 字。")]
        public string? InvoiceNo { get; set; }

        [Display(Name = "請採購單編號")]
        [StringLength(100, ErrorMessage = "請採購單編號不可超過 100 字。")]
        public string? PurchaseRequestNo { get; set; }

        [Display(Name = "購買日期")]
        [DataType(DataType.Date)]
        public DateTime? PurchaseDate { get; set; }

        [Display(Name = "保固到期日")]
        [DataType(DataType.Date)]
        public DateTime? WarrantyEndDate { get; set; }

        [Display(Name = "用途")]
        [StringLength(300, ErrorMessage = "用途不可超過 300 字。")]
        public string? Purpose { get; set; }

        [Display(Name = "備註")]
        [StringLength(1000, ErrorMessage = "備註不可超過 1000 字。")]
        public string? Remarks { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (PurchaseDate.HasValue && WarrantyEndDate.HasValue && WarrantyEndDate.Value.Date < PurchaseDate.Value.Date)
            {
                yield return new ValidationResult("保固到期日不可早於購買日期。", new[] { nameof(WarrantyEndDate) });
            }
        }
    }
}
