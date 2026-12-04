namespace GTec.Domain.Entities;

public class Office
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public string OfficeCode { get; set; } = string.Empty;
    public string OfficeName { get; set; } = string.Empty;
    public string? LocationName { get; set; }
    public string? Phone { get; set; }
    public string? Fax { get; set; }
    public string? PostalCode { get; set; }
    public string? Address { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public long? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
