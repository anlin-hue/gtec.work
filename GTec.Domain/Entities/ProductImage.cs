namespace GTec.Domain.Entities;

public class ProductImage
{
    public long Id { get; set; }
    public int ProductId { get; set; }
    public int? ProductSkuId { get; set; }
    public int? FileMasterId { get; set; }
    public string? ImageUrl { get; set; }
    public string? AltText { get; set; }
    public bool IsPrimary { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; }
    public Product Product { get; set; } = null!;
    public ProductSku? ProductSku { get; set; }
    public FileMaster? FileMaster { get; set; }
}
