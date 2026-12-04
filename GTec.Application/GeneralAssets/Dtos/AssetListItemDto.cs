namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetListItemDto
    {
        public int Id { get; set; }
        public string? AssetNo { get; set; }
        public string AssetName { get; set; } = string.Empty;
        public string? ComputerName { get; set; }
        public string? Brand { get; set; }
        public string? Model { get; set; }
        public string? SerialNo { get; set; }
        public string AssetCategoryCode { get; set; } = string.Empty;
        public string AssetCategoryGroupCode { get; set; } = string.Empty;
        public string AssetCategoryGroupName { get; set; } = string.Empty;
        public string AssetCategoryName { get; set; } = string.Empty;
        public string AssetStatusName { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string? ProjectNo { get; set; }
        public string? ProjectName { get; set; }
        public string? DepartmentName { get; set; }
        public string? AssignedEmployeeName { get; set; }
        public string? AssetLocationName { get; set; }
        public bool IsActive { get; set; }
    }
}
