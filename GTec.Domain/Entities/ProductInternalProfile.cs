namespace GTec.Domain.Entities;

public class ProductInternalProfile
{
    public int ProductId { get; set; }
    public bool IsPurchasable { get; set; } = true;
    public bool IsStockItem { get; set; } = true;
    public bool IsAssetItem { get; set; }
    public bool IsSerialManaged { get; set; }
    public bool IsBatchManaged { get; set; }
    public decimal? SafetyStockLevel { get; set; }
    public string? CostCalculationMethod { get; set; }
    public decimal? StandardCost { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Product Product { get; set; } = null!;
}
