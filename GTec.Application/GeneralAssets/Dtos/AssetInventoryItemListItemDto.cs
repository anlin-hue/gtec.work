namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetInventoryItemListItemDto
    {
        public int Id { get; set; }
        public int AssetInventoryId { get; set; }
        public int AssetId { get; set; }
        public string? AssetNo { get; set; }
        public string AssetName { get; set; } = string.Empty;
        public string? ComputerName { get; set; }
        public string AssetCategoryName { get; set; } = string.Empty;
        public string AssetStatusName { get; set; } = string.Empty;
        public string? DepartmentName { get; set; }
        public string? AssignedEmployeeName { get; set; }
        public string? AssetLocationName { get; set; }
        public string? ResultCode { get; set; }
        public string ResultName { get; set; } = string.Empty;
        public string? ActualAssignedEmployeeName { get; set; }
        public string? ActualAssetLocationName { get; set; }
        public string? DifferenceDescription { get; set; }
        public string? Remarks { get; set; }
        public DateTime? CheckedAt { get; set; }
        public bool IsDifferenceResolved { get; set; }
        public string? ResolutionNote { get; set; }
        public int? ResolutionMovementId { get; set; }
        public DateTime? ResolvedAt { get; set; }
    }
}
