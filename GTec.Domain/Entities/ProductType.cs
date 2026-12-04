namespace GTec.Domain.Entities;

public class ProductType
{
    public int Id { get; set; }
    public string TypeCode { get; set; } = null!;
    public string TypeName { get; set; } = null!;
    public string? Description { get; set; }
    public bool AllowsStock { get; set; }
    public bool AllowsAssetConversion { get; set; }
    public bool AllowsSerialTracking { get; set; }
    public bool AllowsBatchTracking { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public ICollection<ProductCategory> Categories { get; set; } = new List<ProductCategory>();
    public ICollection<Product> Products { get; set; } = new List<Product>();
}
