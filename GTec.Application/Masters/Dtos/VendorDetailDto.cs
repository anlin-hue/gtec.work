namespace GTec.Application.Masters.Dtos
{
    public class VendorDetailDto
    {
        public int Id { get; set; }
        public string? VendorCode { get; set; }
        public string VendorName { get; set; } = string.Empty;
        public string? ShortName { get; set; }
        public string? VendorNameEn { get; set; }
        public string? TaxIdNumber { get; set; }
        public string? BranchName { get; set; }
        public string? Website { get; set; }
        public string? PostalCode { get; set; }
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public string? Fax { get; set; }
        public string? Email { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public IReadOnlyList<VendorCategoryListItemDto> Categories { get; set; } = Array.Empty<VendorCategoryListItemDto>();
        public IReadOnlyList<VendorContactListItemDto> Contacts { get; set; } = Array.Empty<VendorContactListItemDto>();
    }
}
