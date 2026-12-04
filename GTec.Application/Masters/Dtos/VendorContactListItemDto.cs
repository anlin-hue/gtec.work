namespace GTec.Application.Masters.Dtos
{
    public class VendorContactListItemDto
    {
        public int Id { get; set; }
        public int VendorId { get; set; }
        public string ContactName { get; set; } = string.Empty;
        public string? ContactNameEn { get; set; }
        public string? DepartmentName { get; set; }
        public string? JobTitle { get; set; }
        public string? RoleName { get; set; }
        public string? Phone { get; set; }
        public string? PhoneExtension { get; set; }
        public string? Mobile { get; set; }
        public string? Fax { get; set; }
        public string? Email { get; set; }
        public bool IsPrimary { get; set; }
        public bool IsActive { get; set; }
        public string? Remark { get; set; }
        public int SortOrder { get; set; }
    }
}
