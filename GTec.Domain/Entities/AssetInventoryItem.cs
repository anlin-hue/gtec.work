using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 資產盤點快照明細。快照欄位保留建立盤點當下的帳面資料，盤點結果另行記錄。
    /// </summary>
    public class AssetInventoryItem
    {
        public int Id { get; set; }
        public int AssetInventoryId { get; set; }
        public int AssetId { get; set; }

        public string SnapshotAssetDomainCode { get; set; } = "IT";
        public string? SnapshotAssetNo { get; set; }
        public string SnapshotAssetName { get; set; } = string.Empty;
        public string? SnapshotComputerName { get; set; }
        public int SnapshotCompanyId { get; set; }
        public string SnapshotCompanyName { get; set; } = string.Empty;
        public int? SnapshotDepartmentId { get; set; }
        public string? SnapshotDepartmentName { get; set; }
        public int? SnapshotAssignedEmployeeId { get; set; }
        public string? SnapshotAssignedEmployeeName { get; set; }
        public int SnapshotAssetCategoryId { get; set; }
        public string SnapshotAssetCategoryName { get; set; } = string.Empty;
        public int SnapshotAssetStatusId { get; set; }
        public string SnapshotAssetStatusName { get; set; } = string.Empty;
        public int? SnapshotAssetLocationId { get; set; }
        public string? SnapshotAssetLocationName { get; set; }

        public string? ResultCode { get; set; }
        public int? ActualAssignedEmployeeId { get; set; }
        public int? ActualAssetLocationId { get; set; }
        public string? DifferenceDescription { get; set; }
        public string? Remarks { get; set; }
        public long? CheckedBy { get; set; }
        public DateTime? CheckedAt { get; set; }

        public bool IsDifferenceResolved { get; set; }
        public string? ResolutionNote { get; set; }
        public int? ResolutionMovementId { get; set; }
        public long? ResolvedBy { get; set; }
        public DateTime? ResolvedAt { get; set; }

        public AssetInventory? AssetInventory { get; set; }
        public Asset? Asset { get; set; }
        public Employee? ActualAssignedEmployee { get; set; }
        public CommonCode? ActualAssetLocation { get; set; }
        public AssetMovement? ResolutionMovement { get; set; }
    }
}
