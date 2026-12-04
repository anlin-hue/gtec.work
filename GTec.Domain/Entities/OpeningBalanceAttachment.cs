namespace GTec.Domain.Entities;

public class OpeningBalanceAttachment
{
    public int Id { get; set; }
    public int OpeningBalanceItemId { get; set; }
    public int FileMasterId { get; set; }
    public string? Remarks { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
