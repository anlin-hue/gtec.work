namespace GTec.Domain.Entities
{
    /// <summary>
    /// 軟體授權實際使用分配，可綁定電腦、使用者、地點與專案。
    /// </summary>
    public class SoftwareAssignment
    {
        public int Id { get; set; }
        public int SoftwareLicenseId { get; set; }
        public int? DeviceAssetId { get; set; }
        public int? AssignedEmployeeId { get; set; }
        public int? AssetLocationId { get; set; }
        public int? ProjectId { get; set; }
        public DateTime AssignedAt { get; set; }
        public DateTime? UnassignedAt { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Remarks { get; set; }
        public long? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public SoftwareLicense? SoftwareLicense { get; set; }
        public Asset? DeviceAsset { get; set; }
        public Employee? AssignedEmployee { get; set; }
        public CommonCode? AssetLocation { get; set; }
        public Project? Project { get; set; }
    }
}
