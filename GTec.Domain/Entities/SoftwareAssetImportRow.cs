namespace GTec.Domain.Entities
{
    /// <summary>
    /// 軟體資產匯入暫存列。保留來源欄位、正規化結果與主檔比對結果。
    /// </summary>
    public class SoftwareAssetImportRow
    {
        public int Id { get; set; }
        public int BatchId { get; set; }
        public int RowNumber { get; set; }

        public string? ComputerName { get; set; }
        public string? Brand { get; set; }
        public string? ProductName { get; set; }
        public string? AssetNo { get; set; }
        public string? InvoiceNo { get; set; }
        public string? PurchaseRequestNo { get; set; }
        public string? PurchaseDateRaw { get; set; }
        public DateTime? PurchaseDate { get; set; }
        public string? ItemName { get; set; }
        public string? LicenseKey { get; set; }
        public string? LicenseKeyLast5 { get; set; }
        public string? VendorName { get; set; }
        public string? AssignedUserText { get; set; }
        public string? LocationText { get; set; }
        public string? SourceRemarks { get; set; }
        public string? AdministratorEmail { get; set; }
        public string? ProjectNo { get; set; }

        public string? LicenseReferenceNo { get; set; }
        public DateTime? LicenseStartDate { get; set; }
        public DateTime? LicenseEndDate { get; set; }
        public string? LicenseTypeCode { get; set; }

        public int? MatchedDeviceAssetId { get; set; }
        public int? MatchedVendorId { get; set; }
        public int? MatchedEmployeeId { get; set; }
        public int? MatchedLocationId { get; set; }
        public int? MatchedProjectId { get; set; }

        public string RowStatusCode { get; set; } = "PENDING";
        public string? ValidationMessage { get; set; }
        public int? ImportedAssetId { get; set; }
        public DateTime? ImportedAt { get; set; }

        public SoftwareAssetImportBatch? Batch { get; set; }
        public Asset? MatchedDeviceAsset { get; set; }
        public Vendor? MatchedVendor { get; set; }
        public Employee? MatchedEmployee { get; set; }
        public CommonCode? MatchedLocation { get; set; }
        public Project? MatchedProject { get; set; }
        public Asset? ImportedAsset { get; set; }
    }
}
