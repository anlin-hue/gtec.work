namespace GTec.Application.Project.Dtos
{
    public class ProjectPhotoIndexDto
    {
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public int? SelectedAlbumId { get; set; }
        public ProjectPhotoAlbumListItemDto? SelectedAlbum { get; set; }
        public IReadOnlyList<ProjectPhotoAlbumListItemDto> Albums { get; set; } = new List<ProjectPhotoAlbumListItemDto>();
        public IReadOnlyList<ProjectPhotoListItemDto> Photos { get; set; } = new List<ProjectPhotoListItemDto>();
    }
}
