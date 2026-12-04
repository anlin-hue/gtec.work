using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class SoftwareAssetImportRowInputDto
    {
        public int RowNumber { get; set; }

        [StringLength(100)]
        public string? ComputerName { get; set; }

        [StringLength(100)]
        public string? Brand { get; set; }

        [StringLength(200)]
        public string? ProductName { get; set; }

        [StringLength(50)]
        public string? AssetNo { get; set; }

        [StringLength(100)]
        public string? InvoiceNo { get; set; }

        [StringLength(100)]
        public string? PurchaseRequestNo { get; set; }

        [StringLength(50)]
        public string? PurchaseDate { get; set; }

        [StringLength(200)]
        public string? ItemName { get; set; }

        [StringLength(500)]
        public string? LicenseKey { get; set; }

        [StringLength(200)]
        public string? VendorName { get; set; }

        [StringLength(200)]
        public string? AssignedUserText { get; set; }

        [StringLength(200)]
        public string? LocationText { get; set; }

        [StringLength(2000)]
        public string? Remarks { get; set; }

        [EmailAddress]
        [StringLength(320)]
        public string? AdministratorEmail { get; set; }

        [StringLength(6)]
        public string? ProjectNo { get; set; }
    }
}
