using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentDefaultPermissionEditDto
    {
        public int Id { get; set; }

        [Display(Name = "ISO 文件分類")]
        public int? CategoryId { get; set; }

        [Display(Name = "來源標準表單")]
        public int? SourceDocumentId { get; set; }

        [Required(ErrorMessage = "請選擇授權對象類型")]
        [StringLength(50)]
        public string PermissionTargetType { get; set; } = "Department";

        [Required(ErrorMessage = "請輸入授權對象代碼")]
        [StringLength(450)]
        public string PermissionTargetId { get; set; } = string.Empty;

        public bool CanView { get; set; } = true;
        public bool CanDownload { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanVoid { get; set; }
        public bool CanManagePermission { get; set; }

        [Range(1, 9999, ErrorMessage = "優先順序需介於 1 到 9999")]
        public int Priority { get; set; } = 100;

        [StringLength(500)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
