using System;
namespace GTec.Application.Project.Dtos
{
    public class ProjectPhotoListItemDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public int FileMasterId { get; set; }
        public int? ProjectPhotoAlbumId { get; set; }
        public string? AlbumName { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string PhotoCategory { get; set; } = string.Empty;
        public string PhotoCategoryName { get; set; } = string.Empty;
        public string? GroupName { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime? TakenAt { get; set; }
        public string? LocationName { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public int? ImageWidth { get; set; }
        public int? ImageHeight { get; set; }
        public string? CameraMake { get; set; }
        public string? CameraModel { get; set; }
        public int? Orientation { get; set; }
        public DateTime? ExifTakenAt { get; set; }
        public decimal? ExifLatitude { get; set; }
        public decimal? ExifLongitude { get; set; }
        public bool IsCover { get; set; }
        public bool IsProjectCover { get; set; }
        public bool IsPublic { get; set; }
        public int SortOrder { get; set; }
        public string OriginalFileName { get; set; } = string.Empty;
        public string FileExtension { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public string SizeText { get; set; } = string.Empty;
        public int DownloadCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
