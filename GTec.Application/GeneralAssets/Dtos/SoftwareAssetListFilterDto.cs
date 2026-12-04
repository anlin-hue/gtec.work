namespace GTec.Application.GeneralAssets.Dtos
{
    public class SoftwareAssetListFilterDto
    {
        public string? Keyword { get; set; }
        public int? CompanyId { get; set; }
        public int? ProjectId { get; set; }
        public string? LicenseTypeCode { get; set; }
        public string? LicenseStatusCode { get; set; }
        public string? AdministratorEmail { get; set; }
        public bool? IsActive { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; } = "AssetName";
        public string? SortDirection { get; set; } = "asc";
    }
}
