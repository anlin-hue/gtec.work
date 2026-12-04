namespace GTec.Domain.Entities;

public class ProductDocument
{
    public long Id { get; set; }
    public int ProductId { get; set; }
    public int? ProductSkuId { get; set; }
    public int FileMasterId { get; set; }
    public string DocumentTypeCode { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string? Version { get; set; }
    public bool IsPublic { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; }
    public Product Product { get; set; } = null!;
    public ProductSku? ProductSku { get; set; }
    public FileMaster FileMaster { get; set; } = null!;
}
