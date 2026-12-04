namespace GTec.Domain.Entities;

public sealed class UnitTranslation
{
    public int Id { get; set; }
    public int UnitId { get; set; }
    public string Culture { get; set; } = null!;
    public string UnitName { get; set; } = null!;
    public string? DisplaySymbol { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
