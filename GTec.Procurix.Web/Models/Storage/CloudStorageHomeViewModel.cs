using GTec.Application.Storage.Dtos;

namespace GTec.Procurix.Web.Models.Storage
{
    public class CloudStorageHomeViewModel
    {
        public string ProjectId { get; set; } = string.Empty;

        public string BucketName { get; set; } = string.Empty;

        public string EnvironmentPrefix { get; set; } = string.Empty;

        public string Prefix { get; set; } = string.Empty;

        public bool BucketExists { get; set; }

        public string? StatusMessage { get; set; }

        public string? ErrorMessage { get; set; }

        public IReadOnlyList<FileStorageListItemDto> Objects { get; set; } = Array.Empty<FileStorageListItemDto>();
    }
}
