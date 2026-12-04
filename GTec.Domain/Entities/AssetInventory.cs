using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 資產盤點作業主檔。一張盤點作業只屬於一種資產領域，建立時依範圍產生快照明細。
    /// </summary>
    public class AssetInventory
    {
        public int Id { get; set; }
        public string InventoryName { get; set; } = string.Empty;
        public string AssetDomainCode { get; set; } = "IT";
        public DateTime InventoryDate { get; set; }
        public int CompanyId { get; set; }
        public string ScopeType { get; set; } = string.Empty;
        public int? AssetLocationId { get; set; }
        public int? AssetCategoryGroupId { get; set; }
        public int? AssetCategoryId { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Remarks { get; set; }

        public long? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public long? CompletedBy { get; set; }
        public DateTime? CompletedAt { get; set; }

        public Company? Company { get; set; }
        public CommonCode? AssetLocation { get; set; }
        public CommonCode? AssetCategoryGroup { get; set; }
        public CommonCode? AssetCategory { get; set; }
        public ICollection<AssetInventoryItem> Items { get; set; } = new List<AssetInventoryItem>();
    }
}
