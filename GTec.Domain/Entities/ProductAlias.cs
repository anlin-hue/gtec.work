namespace GTec.Domain.Entities;

/// <summary>Human engineering/search names; distinct from source-tuple SKU matching.</summary>
public class ProductAlias
{
    private string _aliasName = string.Empty;
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string AliasName
    {
        get => _aliasName;
        set => _aliasName = (value ?? string.Empty).Trim();
    }
    public string AliasType { get; set; } = "Engineering";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Product Product { get; set; } = null!;
}
