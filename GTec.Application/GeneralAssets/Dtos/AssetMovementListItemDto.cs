namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetMovementListItemDto
    {
        public int Id { get; set; }
        public int AssetId { get; set; }
        public DateTime MovementDate { get; set; }
        public string MovementTypeCode { get; set; } = string.Empty;
        public string MovementTypeName { get; set; } = string.Empty;

        public string FromCompanyName { get; set; } = string.Empty;
        public string? FromDepartmentName { get; set; }
        public string? FromAssignedEmployeeName { get; set; }
        public string? FromAssetLocationName { get; set; }
        public string FromAssetStatusName { get; set; } = string.Empty;

        public string ToCompanyName { get; set; } = string.Empty;
        public string? ToDepartmentName { get; set; }
        public string? ToAssignedEmployeeName { get; set; }
        public string? ToAssetLocationName { get; set; }
        public string ToAssetStatusName { get; set; } = string.Empty;

        public string Reason { get; set; } = string.Empty;
        public string? Remarks { get; set; }
        public long? CreatedBy { get; set; }
        public string? CreatedByName { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
