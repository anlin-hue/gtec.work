namespace GTec.Application.Project.Dtos
{
    public class ProjectProgressTemplateItemListItemDto
    {
        public int Id { get; set; }
        public int TemplateId { get; set; }
        public string ProgressTypeCode { get; set; } = string.Empty;
        public string ProgressTypeName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal WeightPercent { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
    }
}
