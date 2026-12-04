namespace GTec.Domain.Entities;

public class ProductUnitConversion
{
    public long Id { get; set; }
    public int ProductSkuId { get; set; }
    public int FromUnitId { get; set; }
    public int ToUnitId { get; set; }
    public decimal ConversionFactor { get; set; }
    public bool IsDefaultPurchaseConversion { get; set; }
    public bool IsDefaultSalesConversion { get; set; }
    public bool IsActive { get; set; } = true;
    public ProductSku ProductSku { get; set; } = null!;
    public Unit FromUnit { get; set; } = null!;
    public Unit ToUnit { get; set; } = null!;
}
