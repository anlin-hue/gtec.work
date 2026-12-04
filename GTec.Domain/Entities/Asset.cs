using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 共用資產主檔。以 AssetDomainCode 區分電腦、總務、工程與車輛等資產領域。
    /// </summary>
    public class Asset
    {
        public int Id { get; set; }

        public string AssetDomainCode { get; set; } = "IT";
        public string? AssetNo { get; set; }
        public string AssetName { get; set; } = string.Empty;
        public string? ComputerName { get; set; }

        public int AssetCategoryId { get; set; }
        public int AssetStatusId { get; set; }
        public int? AssetLocationId { get; set; }

        public int CompanyId { get; set; }
        public int? ProjectId { get; set; }
        public int? DepartmentId { get; set; }
        public int? AssignedEmployeeId { get; set; }
        public int? VendorId { get; set; }

        public string? Brand { get; set; }
        public string? Model { get; set; }
        public string? SerialNo { get; set; }
        public string? InvoiceNo { get; set; }
        public string? PurchaseRequestNo { get; set; }
        public DateTime? PurchaseDate { get; set; }
        public DateTime? WarrantyEndDate { get; set; }
        public string? Purpose { get; set; }
        public string? Remarks { get; set; }

        public bool IsActive { get; set; } = true;
        public long? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? UpdatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public Company? Company { get; set; }
        public Project? Project { get; set; }
        public Department? Department { get; set; }
        public Employee? AssignedEmployee { get; set; }
        public Vendor? Vendor { get; set; }
        public CommonCode? AssetCategory { get; set; }
        public CommonCode? AssetStatus { get; set; }
        public CommonCode? AssetLocation { get; set; }
    }
}
