namespace GTec.Domain.Entities;

public class ProductAttributeValue
{
    public long Id { get; set; }
    public int ProductId { get; set; }
    public int? ProductSkuId { get; set; }
    public int ProductAttributeId { get; set; }
    public string? ValueText { get; set; }
    public decimal? ValueNumber { get; set; }
    public bool? ValueBoolean { get; set; }
    public DateTime? ValueDate { get; set; }
    public Product Product { get; set; } = null!;
    public ProductSku? ProductSku { get; set; }
    public ProductAttribute ProductAttribute { get; set; } = null!;
}
