namespace GTec.Domain.Entities;

public class ProductSpecElectrical
{
    public int ProductSkuId { get; set; }
    public string Size { get; set; } = null!;
    public string Type { get; set; } = null!;
    public string? MaterialComposition { get; set; }
    public string? Feature { get; set; }
    public string? Spec { get; set; }
    public ProductSku ProductSku { get; set; } = null!;
}
