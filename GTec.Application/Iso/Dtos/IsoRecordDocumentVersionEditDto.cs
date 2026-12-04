using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentVersionEditDto
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "請指定記錄文件。")]
        public int RecordDocumentId { get; set; }

        public string? RecordNo { get; set; }
        public string? RecordTitle { get; set; }

        [Required(ErrorMessage = "請輸入版本。")]
        [StringLength(20, ErrorMessage = "版本長度不可超過 20 個字。")]
        public string VersionNo { get; set; } = "1";

        public int? FileMasterId { get; set; }

        [StringLength(260, ErrorMessage = "原始檔名長度不可超過 260 個字。")]
        public string? OriginalFileName { get; set; }

        [StringLength(260, ErrorMessage = "顯示檔名長度不可超過 260 個字。")]
        public string? DisplayFileName { get; set; }

        [StringLength(500, ErrorMessage = "變更原因長度不可超過 500 個字。")]
        public string? ChangeReason { get; set; }

        [StringLength(1000, ErrorMessage = "變更摘要長度不可超過 1000 個字。")]
        public string? ChangeSummary { get; set; }

        public bool IsCurrent { get; set; }

        [Required(ErrorMessage = "請選擇狀態。")]
        [StringLength(50, ErrorMessage = "狀態長度不可超過 50 個字。")]
        public string Status { get; set; } = "Archived";

        public int? ArchivedByEmployeeId { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public int? ApprovedByEmployeeId { get; set; }
        public DateTime? ApprovedAt { get; set; }

        [StringLength(1000, ErrorMessage = "備註長度不可超過 1000 個字。")]
        public string? Remark { get; set; }
    }
}
