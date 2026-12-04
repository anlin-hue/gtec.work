namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentDefaultPermissionDto
    {
        public int Id { get; set; }
        public int? CategoryId { get; set; }
        public string? CategoryCode { get; set; }
        public string? CategoryName { get; set; }
        public int? SourceDocumentId { get; set; }
        public string? SourceDocumentCode { get; set; }
        public string? SourceDocumentName { get; set; }
        public string ScopeText { get; set; } = string.Empty;
        public string PermissionTargetType { get; set; } = string.Empty;
        public string PermissionTargetId { get; set; } = string.Empty;
        public string PermissionTargetName { get; set; } = string.Empty;
        public bool CanView { get; set; }
        public bool CanDownload { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanVoid { get; set; }
        public bool CanManagePermission { get; set; }
        public int Priority { get; set; }
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
