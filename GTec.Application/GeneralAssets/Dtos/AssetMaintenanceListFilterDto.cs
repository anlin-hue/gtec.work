namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetMaintenanceListFilterDto
    {
        public string? Keyword { get; set; }
        public string? AssetDomainCode { get; set; }
        public string? StatusCode { get; set; }
        public int? AssetId { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
