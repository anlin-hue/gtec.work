using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class SoftwareAssignmentEditDto : IValidatableObject
    {
        public int SoftwareLicenseId { get; set; }
        public int? DeviceAssetId { get; set; }
        public int? AssignedEmployeeId { get; set; }
        public int? AssetLocationId { get; set; }
        public int? ProjectId { get; set; }

        [Required(ErrorMessage = "請輸入分配日期。")]
        public DateTime AssignedAt { get; set; } = DateTime.Today;

        [StringLength(1000)]
        public string? Remarks { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!DeviceAssetId.HasValue && !AssignedEmployeeId.HasValue && !AssetLocationId.HasValue)
            {
                yield return new ValidationResult(
                    "電腦資產、使用人或所在地點至少選擇一項。",
                    new[] { nameof(DeviceAssetId), nameof(AssignedEmployeeId), nameof(AssetLocationId) });
            }
        }
    }
}
