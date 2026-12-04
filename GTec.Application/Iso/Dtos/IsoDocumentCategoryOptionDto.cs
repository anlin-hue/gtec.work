namespace GTec.Application.Iso.Dtos
{
    public class IsoDocumentCategoryOptionDto
    {
        public int Id { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int CategoryLevel { get; set; }
        public string DisplayName => $"{CategoryCode} {CategoryName}";
    }
}
