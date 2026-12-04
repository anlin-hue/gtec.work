namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetLookupOptionDto
    {
        public int Id { get; set; }
        public string? Code { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? SecondaryText { get; set; }
        public int? ParentId { get; set; }
    }
}
