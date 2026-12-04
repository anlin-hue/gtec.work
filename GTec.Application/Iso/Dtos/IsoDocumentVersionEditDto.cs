using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Iso.Dtos
{
    public class IsoDocumentVersionEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "文件")]
        [Required(ErrorMessage = "缺少文件識別碼。")]
        public int? DocumentId { get; set; }

        public string? DocumentCode { get; set; }
        public string? DocumentName { get; set; }

        [Display(Name = "版本")]
        [Required(ErrorMessage = "請輸入版本。")]
        [StringLength(20, ErrorMessage = "版本不可超過 20 字。")]
        public string? VersionNo { get; set; }

        [Display(Name = "發布日期")]
        [Required(ErrorMessage = "請選擇發布日期。")]
        [DataType(DataType.Date)]
        public DateTime? PublishDate { get; set; }

        [Display(Name = "生效日期")]
        [DataType(DataType.Date)]
        public DateTime? EffectiveDate { get; set; }

        [Display(Name = "修訂日期")]
        [DataType(DataType.Date)]
        public DateTime? RevisionDate { get; set; }

        [Display(Name = "修訂摘要")]
        public string? ChangeSummary { get; set; }

        [Display(Name = "原始檔名")]
        [StringLength(255, ErrorMessage = "原始檔名不可超過 255 字。")]
        public string? OriginalFileName { get; set; }

        [Display(Name = "顯示檔名")]
        [StringLength(255, ErrorMessage = "顯示檔名不可超過 255 字。")]
        public string? DisplayFileName { get; set; }

        [Display(Name = "檔案主檔")]
        public int? FileMasterId { get; set; }

        [Display(Name = "版本狀態")]
        [Required(ErrorMessage = "請選擇版本狀態。")]
        [StringLength(30, ErrorMessage = "版本狀態不可超過 30 字。")]
        public string? Status { get; set; } = "Published";

        [Display(Name = "目前版本")]
        public bool IsCurrent { get; set; }

        [Display(Name = "編製人")]
        public int? PreparedByEmployeeId { get; set; }

        [Display(Name = "審查人")]
        public int? ReviewedByEmployeeId { get; set; }

        [Display(Name = "核准人")]
        public int? ApprovedByEmployeeId { get; set; }

        [Display(Name = "核准時間")]
        [DataType(DataType.DateTime)]
        public DateTime? ApprovedAt { get; set; }

        [Display(Name = "發布人")]
        public int? PublishedByEmployeeId { get; set; }

        [Display(Name = "發布時間")]
        [DataType(DataType.DateTime)]
        public DateTime? PublishedAt { get; set; }

        [Display(Name = "備註")]
        [StringLength(500, ErrorMessage = "備註不可超過 500 字。")]
        public string? Remark { get; set; }
    }
}
