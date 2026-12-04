using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// ISO 記錄文件個別授權設定。
    /// </summary>
    public class IsoRecordDocumentPermission
    {
        public int Id { get; set; }
        public int RecordDocumentId { get; set; }
        public string PermissionTargetType { get; set; } = "User";
        public string PermissionTargetId { get; set; } = string.Empty;
        public bool CanView { get; set; } = true;
        public bool CanDownload { get; set; }
        public bool CanEdit { get; set; }
        public bool CanVoid { get; set; }
        public bool CanManagePermission { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public IsoRecordDocument RecordDocument { get; set; } = null!;
    }
}
