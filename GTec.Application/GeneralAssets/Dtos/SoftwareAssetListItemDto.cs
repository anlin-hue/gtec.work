namespace GTec.Application.GeneralAssets.Dtos
{
    public class SoftwareAssetListItemDto
    {
        public int AssetId { get; set; }
        public string AssetName { get; set; } = string.Empty;
        public string? Brand { get; set; }
        public string? Model { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string? ProjectNo { get; set; }
        public string LicenseTypeCode { get; set; } = string.Empty;
        public string LicenseTypeName { get; set; } = string.Empty;
        public string LicenseStatusCode { get; set; } = string.Empty;
        public string LicenseStatusName { get; set; } = string.Empty;
        public string? LicenseKeyLast5 { get; set; }
        public string? AdministratorEmail { get; set; }
        public int SeatCount { get; set; }
        public DateTime? LicenseEndDate { get; set; }
        public int ActiveAssignmentCount { get; set; }
        public string? CurrentDeviceName { get; set; }
        public string? CurrentEmployeeName { get; set; }
        public string? CurrentLocationName { get; set; }
        public bool IsActive { get; set; }
    }
}
