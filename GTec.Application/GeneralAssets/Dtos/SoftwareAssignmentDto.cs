namespace GTec.Application.GeneralAssets.Dtos
{
    public class SoftwareAssignmentDto
    {
        public int Id { get; set; }
        public int SoftwareLicenseId { get; set; }
        public int? DeviceAssetId { get; set; }
        public string? DeviceAssetNo { get; set; }
        public string? DeviceComputerName { get; set; }
        public string? DeviceAssetName { get; set; }
        public int? AssignedEmployeeId { get; set; }
        public string? AssignedEmployeeName { get; set; }
        public int? AssetLocationId { get; set; }
        public string? AssetLocationName { get; set; }
        public int? ProjectId { get; set; }
        public string? ProjectNo { get; set; }
        public string? ProjectName { get; set; }
        public DateTime AssignedAt { get; set; }
        public DateTime? UnassignedAt { get; set; }
        public bool IsActive { get; set; }
        public string? Remarks { get; set; }
    }
}
