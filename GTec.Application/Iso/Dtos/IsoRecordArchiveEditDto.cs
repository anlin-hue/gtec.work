using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordArchiveEditDto
    {
        [Required(ErrorMessage = "請選擇來源標準表單。")]
        public int SourceDocumentId { get; set; }

        public int? SourceDocumentVersionId { get; set; }

        [Required(ErrorMessage = "請輸入記錄標題。")]
        [StringLength(300, ErrorMessage = "記錄標題長度不可超過 300 個字。")]
        public string RecordTitle { get; set; } = string.Empty;

        [StringLength(300, ErrorMessage = "記錄編號長度不可超過 300 個字。")]
        public string? RecordNo { get; set; }

        public string? FormCode { get; set; }
        public string? FormName { get; set; }

        [Required(ErrorMessage = "請選擇歸屬部門。")]
        public int OwnerDepartmentId { get; set; }

        public int? ProjectId { get; set; }

        public int? EmployeeId { get; set; }

        [Required(ErrorMessage = "請選擇關聯類型。")]
        [StringLength(50)]
        public string ReferenceType { get; set; } = "General";

        [StringLength(100, ErrorMessage = "關聯編號長度不可超過 100 個字。")]
        public string ReferenceNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "請輸入記錄日期。")]
        public DateTime RecordDate { get; set; } = DateTime.Today;

        [Range(0, 999, ErrorMessage = "序號需介於 0 到 999；輸入 0 表示由系統自動產生。")]
        public int SequenceNo { get; set; } = 0;

        [Range(0, 100, ErrorMessage = "保存年限需介於 0 到 100 年。")]
        public int? RetentionYears { get; set; } = 5;

        public DateTime? RetentionUntil { get; set; }

        [Required(ErrorMessage = "請選擇存取層級。")]
        [StringLength(50)]
        public string AccessLevel { get; set; } = "Department";

        public bool IsConfidential { get; set; }

        [Required(ErrorMessage = "請選擇狀態。")]
        [StringLength(50)]
        public string Status { get; set; } = "Archived";

        [Required(ErrorMessage = "請輸入版本。")]
        [StringLength(20, ErrorMessage = "版本長度不可超過 20 個字。")]
        public string VersionNo { get; set; } = "1";

        [StringLength(500, ErrorMessage = "變更原因長度不可超過 500 個字。")]
        public string? ChangeReason { get; set; } = "首次歸檔";

        [StringLength(1000, ErrorMessage = "變更摘要長度不可超過 1000 個字。")]
        public string? ChangeSummary { get; set; }

        [StringLength(260, ErrorMessage = "顯示檔名長度不可超過 260 個字。")]
        public string? DisplayFileName { get; set; }

        [StringLength(1000, ErrorMessage = "備註長度不可超過 1000 個字。")]
        public string? Remark { get; set; }

        public int? FileMasterId { get; set; }
        public string? OriginalFileName { get; set; }

        public string? ReturnUrl { get; set; }
    }
}
