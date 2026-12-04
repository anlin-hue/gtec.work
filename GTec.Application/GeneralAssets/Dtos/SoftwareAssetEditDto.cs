using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class SoftwareAssetEditDto : IValidatableObject
    {
        public int? AssetId { get; set; }

        [Required(ErrorMessage = "請輸入軟體名稱。")]
        [StringLength(200)]
        public string AssetName { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Brand { get; set; }

        [StringLength(200)]
        public string? Model { get; set; }

        [Required(ErrorMessage = "請選擇所屬公司。")]
        public int? CompanyId { get; set; }

        public int? ProjectId { get; set; }
        public int? VendorId { get; set; }

        // Optional current-use assignment. Both pickers may remain empty.
        public int? DeviceAssetId { get; set; }
        public int? AssignedEmployeeId { get; set; }
        public int? AssetLocationId { get; set; }

        [DataType(DataType.Date)]
        public DateTime AssignedAt { get; set; } = DateTime.Today;

        [StringLength(1000)]
        public string? AssignmentRemarks { get; set; }

        [StringLength(100)]
        public string? InvoiceNo { get; set; }

        [StringLength(100)]
        public string? PurchaseRequestNo { get; set; }

        [DataType(DataType.Date)]
        public DateTime? PurchaseDate { get; set; }

        [Required(ErrorMessage = "請選擇授權類型。")]
        [StringLength(30)]
        public string LicenseTypeCode { get; set; } = SoftwareLicenseTypeCodes.Perpetual;

        [StringLength(500)]
        public string? LicenseKey { get; set; }

        [EmailAddress(ErrorMessage = "管理員 Email 格式不正確。")]
        [StringLength(320)]
        public string? AdministratorEmail { get; set; }

        [StringLength(150)]
        public string? LicenseReferenceNo { get; set; }

        [Range(1, 100000, ErrorMessage = "授權席次必須大於 0。")]
        public int SeatCount { get; set; } = 1;

        [DataType(DataType.Date)]
        public DateTime? LicenseStartDate { get; set; }

        [DataType(DataType.Date)]
        public DateTime? LicenseEndDate { get; set; }

        public bool AutoRenew { get; set; }

        [Required(ErrorMessage = "請選擇授權狀態。")]
        [StringLength(30)]
        public string LicenseStatusCode { get; set; } = SoftwareLicenseStatusCodes.Available;

        [StringLength(2000)]
        public string? AssetRemarks { get; set; }

        [StringLength(1000)]
        public string? LicenseRemarks { get; set; }

        public bool IsActive { get; set; } = true;
        public bool HasStoredLicenseKey { get; set; }
        public string? StoredLicenseKeyLast5 { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (LicenseStartDate.HasValue && LicenseEndDate.HasValue && LicenseEndDate.Value.Date < LicenseStartDate.Value.Date)
            {
                yield return new ValidationResult(
                    "授權到期日不可早於授權開始日。",
                    new[] { nameof(LicenseEndDate) });
            }
        }
    }
}
