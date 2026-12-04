namespace GTec.Domain.Entities;

public class Product
{
    public int Id { get; set; }
    public string ProductCode { get; set; } = null!;
    public string ProductName { get; set; } = null!;
    public int ProductTypeId { get; set; }
    public int ProductCategoryId { get; set; }
    public int? ProductBrandId { get; set; }
    public int BaseUnitId { get; set; }
    public string? ModelNumber { get; set; }
    public string? ManufacturerPartNumber { get; set; }
    public string? ShortDescription { get; set; }
    public string? Description { get; set; }
    public string? SpecificationSummary { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public ProductType ProductType { get; set; } = null!;
    public ProductCategory ProductCategory { get; set; } = null!;
    public ProductBrand? ProductBrand { get; set; }
    public Unit BaseUnit { get; set; } = null!;
    public ProductInternalProfile? InternalProfile { get; set; }
    public ProductCommerceProfile? CommerceProfile { get; set; }
    public ICollection<ProductSku> Skus { get; set; } = new List<ProductSku>();
    public ICollection<ProductAlias> Aliases { get; set; } = new List<ProductAlias>();
    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
    public ICollection<ProductMedia> Media { get; set; } = new List<ProductMedia>();
    public ICollection<ProductDocument> Documents { get; set; } = new List<ProductDocument>();
}
