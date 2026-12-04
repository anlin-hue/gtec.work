namespace GTec.Domain.Entities;

public class ProductSkuVendor
{
    public long Id { get; set; }
    public int ProductSkuId { get; set; }
    public int VendorId { get; set; }
    public string? VendorProductCode { get; set; }
    public string? VendorProductName { get; set; }
    public string? Remark { get; set; }
    public int PurchaseUnitId { get; set; }
    public decimal MinimumOrderQuantity { get; set; } = 1;
    public int? LeadTimeDays { get; set; }
    public decimal? DefaultPurchasePrice { get; set; }
    public int? CurrencyId { get; set; }
    public bool IsPreferred { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public ProductSku ProductSku { get; set; } = null!;
    public Vendor Vendor { get; set; } = null!;
    public Unit PurchaseUnit { get; set; } = null!;
    public Currency? Currency { get; set; }
}
