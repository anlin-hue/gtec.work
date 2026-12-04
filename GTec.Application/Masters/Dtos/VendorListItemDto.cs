namespace GTec.Application.Masters.Dtos
{
    public class VendorListItemDto
    {
        public int Id { get; set; }
        public string? VendorCode { get; set; }
        public string VendorName { get; set; } = string.Empty;
        public string? ShortName { get; set; }
        public string? VendorNameEn { get; set; }
        public string? TaxIdNumber { get; set; }
        public string? BranchName { get; set; }
        public string? Phone { get; set; }
        public string? Fax { get; set; }
        public string? Email { get; set; }
        public string? Website { get; set; }
        public string? PostalCode { get; set; }
        public string? Address { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int ActiveContactCount { get; set; }
        public IReadOnlyList<string> ActiveContactNames { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> CategoryNames { get; set; } = Array.Empty<string>();
    }
}
