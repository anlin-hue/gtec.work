namespace GTec.Domain.Entities;

public sealed class MaterialRequestCart
{
    public long Id { get; set; }
    public string UserId { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class MaterialRequestCartItem
{
    public long CartId { get; set; }
    public int ProductSkuId { get; set; }
    public ProductSku ProductSku { get; set; } = null!;
    public int UnitId { get; set; }
    public decimal Quantity { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
