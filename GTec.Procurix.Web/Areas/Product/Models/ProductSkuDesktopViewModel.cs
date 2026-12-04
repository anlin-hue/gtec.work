using System.ComponentModel.DataAnnotations;
using GTec.Domain.Entities;
using GTec.Infrastructure.Services.Products;

namespace GTec.Procurix.Web.Areas.Product.Models;

public sealed class ProductSkuDesktopViewModel
{
    public int Id { get; set; }
    public bool IsSku { get; set; }
    public int SourceSkuId { get; set; }
    public string ReturnUrl { get; set; } = "/Inventory/StockLookup?tab=item";
    [Required(ErrorMessage = "請填寫名稱。"), StringLength(200)] public string Name { get; set; } = "";
    [StringLength(100)] public string? ModelNumber { get; set; }
    [StringLength(4000)] public string? Description { get; set; }
    [StringLength(100)] public string? ManufacturerPartNumber { get; set; }
    public int CategoryId { get; set; }
    public int? BrandId { get; set; }
    public int BaseUnitId { get; set; }
    public int? PurchaseUnitId { get; set; }
    public int? SalesUnitId { get; set; }
    public string? NamingConfirmation { get; set; }
    public DateTime? ExpectedUpdatedAt { get; set; }
    public List<DesktopAttributeInput> Attributes { get; set; } = [];
    public GTec.Domain.Entities.Product Product { get; set; } = null!;
    public ProductSku? Sku { get; set; }
    public string SuggestedName { get; set; } = "";
    public bool HasHistory { get; set; }
    public IReadOnlyList<ProductSku> Skus { get; set; } = [];
    public IReadOnlyDictionary<int, decimal> Stock { get; set; } = new Dictionary<int, decimal>();
    public IReadOnlyDictionary<int, string> SpecSummary { get; set; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, string> SuggestedSkuNames { get; set; } = new Dictionary<int, string>();
    public IReadOnlyList<ProductCategory> Categories { get; set; } = [];
    public IReadOnlyList<ProductBrand> Brands { get; set; } = [];
    public IReadOnlyList<Unit> Units { get; set; } = [];
    public IReadOnlyList<ProductAttribute> AttributeMasters { get; set; } = [];
    public HashSet<int> RequiredAttributeIds { get; set; } = [];
    public IReadOnlyList<ProductSkuPhoto> Photos { get; set; } = [];
    public IReadOnlyList<ProductSkuVendor> Vendors { get; set; } = [];
    public HashSet<string> Permissions { get; set; } = [];
    public bool Can(string code) => Permissions.Contains(code);
    public ProductSkuCrudService.EditInput Input() => new(Name, ModelNumber, Description, ManufacturerPartNumber,
        CategoryId, BrandId, BaseUnitId, PurchaseUnitId, SalesUnitId, ExpectedUpdatedAt,
        Attributes.Select(x => new ProductSkuCrudService.AttributeInput(x.AttributeId, x.Text, x.Number, x.Boolean, x.Date)).ToArray(), NamingConfirmation);
}

public sealed class DesktopAttributeInput
{
    public int AttributeId { get; set; }
    public string? Text { get; set; }
    public decimal? Number { get; set; }
    public bool? Boolean { get; set; }
    public DateTime? Date { get; set; }
}
