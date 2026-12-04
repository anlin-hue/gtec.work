namespace GTec.Domain.Entities;

public class ProductSpecValve
{
    public int ProductSkuId { get; set; }
    public string Size { get; set; } = null!;
    public string? BodyMaterial { get; set; }
    public string? PressureRating { get; set; }
    public string? ConnectionType { get; set; }
    public string? ModelNumber { get; set; }
    public string? ValveType { get; set; }
    public string? ApplicableFluid { get; set; }
    public ProductSku ProductSku { get; set; } = null!;
}
