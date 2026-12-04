namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetFileListItemDto
    {
        public int FileMasterId { get; set; }
        public int AssetId { get; set; }
        public string? AssetNo { get; set; }
        public string AssetName { get; set; } = string.Empty;
        public string FileCategory { get; set; } = string.Empty;
        public string FileCategoryName { get; set; } = string.Empty;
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
