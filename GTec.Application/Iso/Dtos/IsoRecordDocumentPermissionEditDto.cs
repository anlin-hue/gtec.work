using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentPermissionEditDto
    {
        public int Id { get; set; }

        [Required]
        public int RecordDocumentId { get; set; }
        public string? RecordNo { get; set; }
        public string? RecordTitle { get; set; }

        [Required(ErrorMessage = "請選擇授權對象類型")]
        [StringLength(50)]
        public string PermissionTargetType { get; set; } = "User";

        [Required(ErrorMessage = "請輸入授權對象代碼")]
        [StringLength(450)]
        public string PermissionTargetId { get; set; } = string.Empty;

        public bool CanView { get; set; } = true;
        public bool CanDownload { get; set; }
        public bool CanEdit { get; set; }
        public bool CanVoid { get; set; }
        public bool CanManagePermission { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
