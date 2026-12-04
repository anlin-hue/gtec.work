namespace GTec.Domain.Entities;

public class ProductSpecFastener
{
    public int ProductSkuId { get; set; }
    public string Type { get; set; } = null!;
    public string Size { get; set; } = null!;
    public string? Length { get; set; }
    public string? MaterialComposition { get; set; }
    public ProductSku ProductSku { get; set; } = null!;
}
