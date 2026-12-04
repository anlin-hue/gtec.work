namespace GTec.Procurix.Web.Areas.GeneralAssets.Models
{
    public class AssetDashboardViewModel
    {
        public int ActiveAssetCount { get; set; }
        public int ArchivedAssetCount { get; set; }
        public int ItAssetCount { get; set; }
        public int GeneralAssetCount { get; set; }
        public int SoftwareAssetCount { get; set; }
        public int SoftwareAvailableCount { get; set; }
        public int SoftwareAssignedCount { get; set; }
        public int SoftwareExpiredCount { get; set; }
        public int SoftwareCancelledCount { get; set; }
        public int InProgressInventoryCount { get; set; }
        public int CompletedInventoryCount { get; set; }
        public int PendingInventoryItemCount { get; set; }
        public int UnresolvedDifferenceCount { get; set; }
        public int ActiveLoanCount { get; set; }
        public int OverdueLoanCount { get; set; }
        public int ReturnedLoanCount { get; set; }
        public int PendingDisposalCount { get; set; }
        public int CompletedDisposalCount { get; set; }
        public int CancelledDisposalCount { get; set; }
        public IReadOnlyList<AssetDashboardDomainItemViewModel> Domains { get; set; } = Array.Empty<AssetDashboardDomainItemViewModel>();
        public IReadOnlyList<AssetDashboardStatusItemViewModel> Statuses { get; set; } = Array.Empty<AssetDashboardStatusItemViewModel>();
        public IReadOnlyList<AssetDashboardRecentInventoryViewModel> RecentInventories { get; set; } = Array.Empty<AssetDashboardRecentInventoryViewModel>();
    }

    public class AssetDashboardDomainItemViewModel
    {
        public string DomainCode { get; set; } = string.Empty;
        public string DomainName { get; set; } = string.Empty;
        public int TotalCount { get; set; }
        public int InUseCount { get; set; }
        public int SpareCount { get; set; }
        public int RepairCount { get; set; }
    }

    public class AssetDashboardStatusItemViewModel
    {
        public int StatusId { get; set; }
        public string StatusCode { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        public int Count { get; set; }
        public decimal Percentage { get; set; }
    }

    public class AssetDashboardRecentInventoryViewModel
    {
        public int Id { get; set; }
        public string InventoryName { get; set; } = string.Empty;
        public string AssetDomainCode { get; set; } = string.Empty;
        public string AssetDomainName { get; set; } = string.Empty;
        public DateTime InventoryDate { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int TotalCount { get; set; }
        public int CheckedCount { get; set; }
        public int DifferenceCount { get; set; }
        public int UnresolvedDifferenceCount { get; set; }
    }
}
