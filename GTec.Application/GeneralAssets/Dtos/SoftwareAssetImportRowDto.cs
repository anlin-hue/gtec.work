namespace GTec.Application.GeneralAssets.Dtos
{
    public class SoftwareAssetImportRowDto
    {
        public int Id { get; set; }
        public int RowNumber { get; set; }
        public string? ComputerName { get; set; }
        public string? Brand { get; set; }
        public string? ProductName { get; set; }
        public string? AssetNo { get; set; }
        public string? InvoiceNo { get; set; }
        public string? PurchaseRequestNo { get; set; }
        public DateTime? PurchaseDate { get; set; }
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
        public string RowStatusCode { get; set; } = string.Empty;
        public string? ValidationMessage { get; set; }
        public int? ImportedAssetId { get; set; }
    }
}
