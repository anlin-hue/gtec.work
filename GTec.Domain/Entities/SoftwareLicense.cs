namespace GTec.Domain.Entities
{
    /// <summary>
    /// 軟體授權主檔。AssetId 對應 asset.Asset 的 SOFTWARE 類別資產。
    /// 管理員 Email 僅記錄授權歸屬的 Microsoft／Autodesk 等雲端帳號。
    /// </summary>
    public class SoftwareLicense
    {
        public int AssetId { get; set; }
        public string LicenseTypeCode { get; set; } = "PERPETUAL";
        public string? LicenseKey { get; set; }
        public string? LicenseKeyLast5 { get; set; }
        public string? AdministratorEmail { get; set; }
        public string? LicenseReferenceNo { get; set; }
        public int SeatCount { get; set; } = 1;
        public DateTime? LicenseStartDate { get; set; }
        public DateTime? LicenseEndDate { get; set; }
        public bool AutoRenew { get; set; }
        public string LicenseStatusCode { get; set; } = "AVAILABLE";
        public string? Remarks { get; set; }
        public long? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public Asset? Asset { get; set; }
        public ICollection<SoftwareAssignment> Assignments { get; set; } = new List<SoftwareAssignment>();
    }
}
