namespace GTec.Domain.Entities;

public class ProductSpecPlasticPipe
{
    public int ProductSkuId { get; set; }
    public string NominalDiameter { get; set; } = null!;
    public decimal? OuterDiameter { get; set; }
    public decimal? Thickness { get; set; }
    public decimal? Length { get; set; }
    public string? PipeType { get; set; }
    public string? Color { get; set; }
    public ProductSku ProductSku { get; set; } = null!;
}
