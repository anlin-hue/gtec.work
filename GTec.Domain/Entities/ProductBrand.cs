namespace GTec.Domain.Entities;

public class ProductBrand
{
    public int Id { get; set; }
    public string BrandCode { get; set; } = null!;
    public string BrandName { get; set; } = null!;
    public string? Description { get; set; }
    public string? Website { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public ICollection<Product> Products { get; set; } = new List<Product>();
}
