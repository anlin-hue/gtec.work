namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetInventoryListItemDto
    {
        public int Id { get; set; }
        public string InventoryName { get; set; } = string.Empty;
        public string AssetDomainCode { get; set; } = string.Empty;
        public string AssetDomainName { get; set; } = string.Empty;
        public DateTime InventoryDate { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string ScopeType { get; set; } = string.Empty;
        public string ScopeName { get; set; } = string.Empty;
        public string? ScopeConditionName { get; set; }
        public string Status { get; set; } = string.Empty;
        public int TotalCount { get; set; }
        public int CheckedCount { get; set; }
        public int DifferenceCount { get; set; }
        public int UnresolvedDifferenceCount { get; set; }
    }
}
