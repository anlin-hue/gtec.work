namespace GTec.Domain.Entities;

public class ProductSpecFlange
{
    public int ProductSkuId { get; set; }
    public string Size { get; set; } = null!;
    public string? Standard { get; set; }
    public string? Rating { get; set; }
    public string? Type { get; set; }
    public string? MaterialComposition { get; set; }
    public ProductSku ProductSku { get; set; } = null!;
}
