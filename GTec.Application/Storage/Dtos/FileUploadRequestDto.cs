namespace GTec.Application.Storage.Dtos
{
    public class FileUploadRequestDto
    {
        public bool ReportCompensationFailure { get; set; }
        public Stream Content { get; set; } = Stream.Null;

        public string OriginalFileName { get; set; } = string.Empty;

        public string? DisplayName { get; set; }

        public string? ContentType { get; set; }

        public long FileSizeBytes { get; set; }

        public string Prefix { get; set; } = string.Empty;

        public string ModuleCode { get; set; } = "HOME";

        public string ReferenceType { get; set; } = "HOME";

        public string ReferenceId { get; set; } = "HOME";

        public string FileCategory { get; set; } = "downloads";

        public string? VersionNo { get; set; }

        public string? Description { get; set; }

        public string SourceType { get; set; } = "UPLOAD";

        public string AccessScope { get; set; } = "PRIVATE";

        public bool IsPublic { get; set; } = false;

        public bool IsDownloadable { get; set; } = true;

        public int SortOrder { get; set; } = 0;

        public string? UserId { get; set; }
    }
}
