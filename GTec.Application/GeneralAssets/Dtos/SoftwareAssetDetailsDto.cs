namespace GTec.Application.GeneralAssets.Dtos
{
    public class SoftwareAssetDetailsDto
    {
        public int AssetId { get; set; }
        public string AssetName { get; set; } = string.Empty;
        public string? AssetNo { get; set; }
        public string? Brand { get; set; }
        public string? Model { get; set; }
        public int CompanyId { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public int? ProjectId { get; set; }
        public string? ProjectNo { get; set; }
        public string? ProjectName { get; set; }
        public int? VendorId { get; set; }
        public string? VendorName { get; set; }
        public string? InvoiceNo { get; set; }
        public string? PurchaseRequestNo { get; set; }
        public DateTime? PurchaseDate { get; set; }
        public string LicenseTypeCode { get; set; } = string.Empty;
        public string LicenseTypeName { get; set; } = string.Empty;
        public string? LicenseKey { get; set; }
        public string? LicenseKeyLast5 { get; set; }
        public bool HasLicenseKey { get; set; }
        public string? AdministratorEmail { get; set; }
        public string? LicenseReferenceNo { get; set; }
        public int SeatCount { get; set; }
        public DateTime? LicenseStartDate { get; set; }
        public DateTime? LicenseEndDate { get; set; }
        public bool AutoRenew { get; set; }
        public string LicenseStatusCode { get; set; } = string.Empty;
        public string LicenseStatusName { get; set; } = string.Empty;
        public string? AssetRemarks { get; set; }
        public string? LicenseRemarks { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public IReadOnlyList<SoftwareAssignmentDto> Assignments { get; set; } = Array.Empty<SoftwareAssignmentDto>();
    }
}
