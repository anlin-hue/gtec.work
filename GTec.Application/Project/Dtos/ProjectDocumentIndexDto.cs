using GTec.Application.Common.Models;
using GTec.Application.Iso.Dtos;

namespace GTec.Application.Project.Dtos
{
    public class ProjectDocumentIndexDto
    {
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public IReadOnlyList<ProjectDocumentListItemDto> ProjectDocuments { get; set; } = new List<ProjectDocumentListItemDto>();
        public PagedResult<IsoRecordDocumentListItemDto> IsoRecordDocuments { get; set; } = new PagedResult<IsoRecordDocumentListItemDto>();
        public string ActiveSection { get; set; } = "PROJECT_DOCUMENTS";
    }
}
