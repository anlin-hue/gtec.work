namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetInventoryListFilterDto
    {
        public string? Keyword { get; set; }
        public string? AssetDomainCode { get; set; }
        public string? Status { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
