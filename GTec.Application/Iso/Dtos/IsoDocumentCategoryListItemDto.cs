namespace GTec.Application.Iso.Dtos
{
    public class IsoDocumentCategoryListItemDto
    {
        public int Id { get; set; }
        public int? ParentCategoryId { get; set; }
        public string? ParentCategoryName { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string? CategoryNameEn { get; set; }
        public int CategoryLevel { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public int ChildCategoryCount { get; set; }
        public int DocumentCount { get; set; }
    }
}
