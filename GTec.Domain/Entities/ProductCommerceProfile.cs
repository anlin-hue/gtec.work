namespace GTec.Domain.Entities;

public class ProductCommerceProfile
{
    public int ProductId { get; set; }
    public bool IsSellable { get; set; }
    public bool IsPublished { get; set; }
    public string? Slug { get; set; }
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
    public decimal? ReferencePrice { get; set; }
    public int DisplayOrder { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Product Product { get; set; } = null!;
}
