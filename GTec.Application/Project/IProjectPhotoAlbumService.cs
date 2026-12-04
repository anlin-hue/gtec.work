using GTec.Application.Project.Dtos;

namespace GTec.Application.Project
{
    public interface IProjectPhotoAlbumService
    {
        Task<IReadOnlyList<ProjectPhotoAlbumListItemDto>> GetListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default);
        Task<ProjectPhotoAlbumEditDto?> GetForEditAsync(int id, CancellationToken cancellationToken = default);
        Task<int> CreateAsync(ProjectPhotoAlbumEditDto input, string? userId, CancellationToken cancellationToken = default);
        Task UpdateAsync(ProjectPhotoAlbumEditDto input, string? userId, CancellationToken cancellationToken = default);
        Task DeleteAsync(int projectId, int id, string? userId, CancellationToken cancellationToken = default);
    }
}
