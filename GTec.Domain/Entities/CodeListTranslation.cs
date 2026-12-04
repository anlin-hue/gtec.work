namespace GTec.Domain.Entities;

public sealed class CodeListTranslation
{
    public int Id { get; set; }
    public int CodeListId { get; set; }
    public string Culture { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
