namespace GTec.Domain.Entities;

public class ProductSpecAuxiliary
{
    public int ProductSkuId { get; set; }
    public string Type { get; set; } = null!;
    public string? Capacity { get; set; }
    public string? Color { get; set; }
    public ProductSku ProductSku { get; set; } = null!;
}
