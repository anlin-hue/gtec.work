namespace GTec.Domain.Entities;

public class OfficeExtension
{
    public int Id { get; set; }
    public int OfficeId { get; set; }
    public string ExtensionNo { get; set; } = string.Empty;
    public int? EmployeeId { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public int? SeatRow { get; set; }
    public int? SeatColumn { get; set; }
    public string? SeatLabel { get; set; }
    public bool IsActive { get; set; } = true;
    public long? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
