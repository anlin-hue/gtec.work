namespace GTec.Domain.Entities;

public class ProductAttribute
{
    public int Id { get; set; }
    public string AttributeCode { get; set; } = null!;
    public string AttributeName { get; set; } = null!;
    public string DataType { get; set; } = null!;
    // R06: Option choices belong to the existing attribute master, never to a free-form relation.
    public string? AllowedValuesJson { get; set; }
    public int? UnitId { get; set; }
    public bool IsFilterable { get; set; }
    public bool IsComparable { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public Unit? Unit { get; set; }
    public ICollection<CategoryAttribute> CategoryAttributes { get; set; } = new List<CategoryAttribute>();
    public ICollection<ProductAttributeValue> Values { get; set; } = new List<ProductAttributeValue>();
}
