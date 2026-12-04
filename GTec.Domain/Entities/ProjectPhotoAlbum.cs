namespace GTec.Domain.Entities
{
    public class ProjectPhotoAlbum
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string AlbumName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? CoverProjectPhotoId { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }

        public Project? Project { get; set; }
        public ProjectPhoto? CoverProjectPhoto { get; set; }
        public ICollection<ProjectPhoto> Photos { get; set; } = new List<ProjectPhoto>();
    }
}
