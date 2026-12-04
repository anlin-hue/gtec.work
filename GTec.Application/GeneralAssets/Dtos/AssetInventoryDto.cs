namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetInventoryDto
    {
        public int Id { get; set; }
        public string InventoryName { get; set; } = string.Empty;
        public string AssetDomainCode { get; set; } = string.Empty;
        public string AssetDomainName { get; set; } = string.Empty;
        public DateTime InventoryDate { get; set; }
        public int CompanyId { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string ScopeType { get; set; } = string.Empty;
        public string ScopeName { get; set; } = string.Empty;
        public int? AssetLocationId { get; set; }
        public string? AssetLocationName { get; set; }
        public int? AssetCategoryGroupId { get; set; }
        public string? AssetCategoryGroupName { get; set; }
        public int? AssetCategoryId { get; set; }
        public string? AssetCategoryName { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Remarks { get; set; }
        public int TotalCount { get; set; }
        public int CheckedCount { get; set; }
        public int NormalCount { get; set; }
        public int DifferenceCount { get; set; }
        public int PendingCount { get; set; }
        public int UnresolvedDifferenceCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
    }
}
