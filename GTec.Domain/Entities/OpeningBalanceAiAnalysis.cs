namespace GTec.Domain.Entities;

public class OpeningBalanceAiAnalysis
{
    public int Id { get; set; }
    public int OpeningBalanceItemId { get; set; }
    public int? OpeningBalanceAttachmentId { get; set; }
    public string? ProviderCode { get; set; }
    public string? ModelCode { get; set; }
    public string Status { get; set; } = "Pending";
    public string? ResultJson { get; set; }
    public string? ErrorMessage { get; set; }
    public decimal? ApiCost { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
