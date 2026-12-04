namespace GTec.Domain.Entities;

public class ProductSpecMetalPipe
{
    public int ProductSkuId { get; set; }
    public string? SizeA { get; set; }
    public string? SizeB { get; set; }
    public decimal? OuterDiameter { get; set; }
    public decimal? Thickness { get; set; }
    public string? Schedule { get; set; }
    public decimal? Length { get; set; }
    public string? Grade { get; set; }
    public string? SurfaceTreatment { get; set; }
    public ProductSku ProductSku { get; set; } = null!;
}
