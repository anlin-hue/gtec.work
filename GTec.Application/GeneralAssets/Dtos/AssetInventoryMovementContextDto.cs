namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetInventoryMovementContextDto
    {
        public int AssetInventoryId { get; set; }
        public int AssetId { get; set; }
        public string ResultCode { get; set; } = string.Empty;
        public string RequiredMovementTypeCode { get; set; } = string.Empty;
        public int? ActualAssignedEmployeeId { get; set; }
        public int? ActualAssetLocationId { get; set; }
    }
}
