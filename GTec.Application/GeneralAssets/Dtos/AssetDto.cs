namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetDto
    {
        public int Id { get; set; }
        public string AssetDomainCode { get; set; } = string.Empty;
        public string AssetDomainName { get; set; } = string.Empty;
        public string? AssetNo { get; set; }
        public string AssetName { get; set; } = string.Empty;
        public string? ComputerName { get; set; }

        public int AssetCategoryId { get; set; }
        public string AssetCategoryCode { get; set; } = string.Empty;
        public int? AssetCategoryGroupId { get; set; }
        public string AssetCategoryGroupCode { get; set; } = string.Empty;
        public string AssetCategoryGroupName { get; set; } = string.Empty;
        public string AssetCategoryName { get; set; } = string.Empty;
        public int AssetStatusId { get; set; }
        public string AssetStatusCode { get; set; } = string.Empty;
        public string AssetStatusName { get; set; } = string.Empty;
        public int? AssetLocationId { get; set; }
        public string? AssetLocationName { get; set; }

        public int CompanyId { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public int? ProjectId { get; set; }
        public string? ProjectNo { get; set; }
        public string? ProjectName { get; set; }
        public int? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public int? AssignedEmployeeId { get; set; }
        public string? AssignedEmployeeName { get; set; }
        public string? AssignedEmployeeEmail { get; set; }
        public int? VendorId { get; set; }
        public string? VendorName { get; set; }

        public string? Brand { get; set; }
        public string? Model { get; set; }
        public string? SerialNo { get; set; }
        public string? InvoiceNo { get; set; }
        public string? PurchaseRequestNo { get; set; }
        public DateTime? PurchaseDate { get; set; }
        public DateTime? WarrantyEndDate { get; set; }
        public string? Purpose { get; set; }
        public string? Remarks { get; set; }

        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
