namespace GTec.Domain.Entities
{
    public class ProjectPhoto
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public int FileMasterId { get; set; }
        public int? ProjectPhotoAlbumId { get; set; }
        public string PhotoCategory { get; set; } = null!;
        public string? GroupName { get; set; }
        public string Title { get; set; } = null!;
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
        public bool IsPublic { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }

        public Project? Project { get; set; }
        public FileMaster? FileMaster { get; set; }
        public ProjectPhotoAlbum? ProjectPhotoAlbum { get; set; }
    }
}
