namespace GTec.Application.Storage.Dtos
{
    public class FileStorageListItemDto
    {
        public int? FileMasterId { get; set; }

        public string ObjectName { get; set; } = string.Empty;

        public string DisplayName { get; set; } = string.Empty;

        public string OriginalFileName { get; set; } = string.Empty;

        public string StoredFileName { get; set; } = string.Empty;

        public string ContentType { get; set; } = string.Empty;

        public string FileCategory { get; set; } = string.Empty;

        public string AccessScope { get; set; } = string.Empty;

        public string SourceType { get; set; } = string.Empty;

        public int SortOrder { get; set; }

        public bool IsPublic { get; set; }

        public bool IsDownloadable { get; set; }

        public string SizeText { get; set; } = "0";

        public DateTime? UpdatedAt { get; set; }

        public int DownloadCount { get; set; }

        public bool HasDatabaseRecord { get; set; }
    }
}
