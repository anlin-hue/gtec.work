namespace GTec.Application.Masters.Dtos
{
    public class VendorCategoryListItemDto
    {
        public int Id { get; set; }
        public int VendorId { get; set; }
        public int CategoryCodeId { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public bool IsPrimary { get; set; }
        public bool IsActive { get; set; }
        public string? Remark { get; set; }
        public int SortOrder { get; set; }
    }
}
