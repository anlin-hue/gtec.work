namespace GTec.Domain.Entities;

public class ProductSpecFitting
{
    public int ProductSkuId { get; set; }
    public string Size1 { get; set; } = null!;
    public string? Size2 { get; set; }
    public string? Size3 { get; set; }
    public string Type { get; set; } = null!;
    public string? MaterialComposition { get; set; }
    public string? ConnectionMethod { get; set; }
    public string? Rating { get; set; }
    public decimal? Angle { get; set; }
    public ProductSku ProductSku { get; set; } = null!;
}
