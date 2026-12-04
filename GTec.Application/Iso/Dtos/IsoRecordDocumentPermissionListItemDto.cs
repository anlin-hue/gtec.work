namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentPermissionListItemDto
    {
        public int Id { get; set; }
        public int RecordDocumentId { get; set; }
        public string RecordNo { get; set; } = string.Empty;
        public string RecordTitle { get; set; } = string.Empty;
        public string PermissionTargetType { get; set; } = string.Empty;
        public string PermissionTargetId { get; set; } = string.Empty;
        public string PermissionTargetName { get; set; } = string.Empty;
        public bool CanView { get; set; }
        public bool CanDownload { get; set; }
        public bool CanEdit { get; set; }
        public bool CanVoid { get; set; }
        public bool CanManagePermission { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
