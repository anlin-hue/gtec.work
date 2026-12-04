namespace GTec.Domain.Entities;

public class CategoryAttribute
{
    public int ProductCategoryId { get; set; }
    public int ProductAttributeId { get; set; }
    public bool IsRequired { get; set; }
    public bool IsSkuAttribute { get; set; }
    public int SortOrder { get; set; }
    public ProductCategory ProductCategory { get; set; } = null!;
    public ProductAttribute ProductAttribute { get; set; } = null!;
}
