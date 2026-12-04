using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectDocumentListItemDto
    {
        public int DocumentId { get; set; }
        public int? CurrentVersionId { get; set; }
        public int FileMasterId { get; set; }
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string DocumentCategory { get; set; } = string.Empty;
        public string DocumentCategoryName { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string OriginalFileName { get; set; } = string.Empty;
        public string FileExtension { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public string SizeText { get; set; } = string.Empty;
        public string ObjectName { get; set; } = string.Empty;
        public string? VersionNo { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public int DownloadCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
