namespace GTec.Application.Project.Dtos
{
    public class ProjectBusinessAttachmentDto
    {
        public long AttachmentId { get; set; }
        public int FileMasterId { get; set; }
        public int ReferenceId { get; set; }
        public string ReferenceType { get; set; } = string.Empty;
        public string FileCategory { get; set; } = string.Empty;
        public string FileCategoryName { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string OriginalFileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public string SizeText { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? CreatedById { get; set; }
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ProjectBusinessAttachmentSectionDto
    {
        public int ReferenceId { get; set; }
        public int ProjectContractId { get; set; }
        public int ProjectId { get; set; }
        public string ReferenceType { get; set; } = string.Empty;
        public string ControllerName { get; set; } = string.Empty;
        public string Title { get; set; } = "附件";
        public string DefaultCategory { get; set; } = "OTHER";
        public IReadOnlyList<ProjectBusinessAttachmentDto> Files { get; set; } = Array.Empty<ProjectBusinessAttachmentDto>();
    }
}
