using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectPhotoAlbumListItemDto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string AlbumName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? CoverProjectPhotoId { get; set; }
        public int PhotoCount { get; set; }
        public long TotalBytes { get; set; }
        public string TotalSizeText { get; set; } = string.Empty;
        public DateTime? LatestTakenAt { get; set; }
        public DateTime? LatestCreatedAt { get; set; }
        public string LocationSummary { get; set; } = string.Empty;
        public bool IsProjectCoverAlbum { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
    }
}
