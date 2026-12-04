using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "記錄編號")]
        [StringLength(300)]
        public string? RecordNo { get; set; }

        [Required(ErrorMessage = "請輸入記錄標題。")]
        [StringLength(300)]
        public string RecordTitle { get; set; } = string.Empty;

        [Required(ErrorMessage = "請選擇來源標準表單。")]
        public int SourceDocumentId { get; set; }

        public int? SourceDocumentVersionId { get; set; }

        [Required(ErrorMessage = "請輸入表單代碼。")]
        [StringLength(100)]
        public string FormCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "請輸入表單名稱。")]
        [StringLength(200)]
        public string FormName { get; set; } = string.Empty;

        [Required(ErrorMessage = "請選擇歸屬部門。")]
        public int OwnerDepartmentId { get; set; }

        public int? ProjectId { get; set; }

        public int? EmployeeId { get; set; }

        [Required(ErrorMessage = "請選擇關聯類型。")]
        [StringLength(50)]
        public string ReferenceType { get; set; } = "General";

        [StringLength(100)]
        public string ReferenceNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "請輸入記錄日期。")]
        public DateTime RecordDate { get; set; } = DateTime.Today;

        [Range(1, 999, ErrorMessage = "序號需介於 1 到 999。")]
        public int SequenceNo { get; set; } = 1;

        public int? RetentionYears { get; set; }
        public DateTime? RetentionUntil { get; set; }

        [Required(ErrorMessage = "請選擇存取層級。")]
        [StringLength(50)]
        public string AccessLevel { get; set; } = "Department";

        public bool IsConfidential { get; set; }

        [Required(ErrorMessage = "請選擇狀態。")]
        [StringLength(50)]
        public string Status { get; set; } = "Archived";

        [StringLength(1000)]
        public string? Remark { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
