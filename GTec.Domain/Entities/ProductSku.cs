namespace GTec.Domain.Entities;

public class ProductSku
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string SkuCode { get; set; } = null!;
    public string? SkuName { get; set; }
    public string? Barcode { get; set; }
    public string? ManufacturerPartNumber { get; set; }
    public int BaseUnitId { get; set; }
    public int? PurchaseUnitId { get; set; }
    public int? SalesUnitId { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Product Product { get; set; } = null!;
    public Unit BaseUnit { get; set; } = null!;
    public Unit? PurchaseUnit { get; set; }
    public Unit? SalesUnit { get; set; }
    public ICollection<ProductAttributeValue> AttributeValues { get; set; } = new List<ProductAttributeValue>();
    public ICollection<ProductSkuVendor> Vendors { get; set; } = new List<ProductSkuVendor>();
    public ICollection<ProductUnitConversion> UnitConversions { get; set; } = new List<ProductUnitConversion>();
}
