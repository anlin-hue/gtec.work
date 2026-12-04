using System.ComponentModel.DataAnnotations;
using GTec.Infrastructure.Services.Products;

namespace GTec.Procurix.Web.Areas.Product.Models;

public sealed class SkuCreateViewModel
{
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever, Microsoft.AspNetCore.Mvc.ModelBinding.Validation.ValidateNever]
    public ProductSkuDesktopViewModel Form { get; set; } = null!;
    [StringLength(200)] public string? Name { get; set; }
    [StringLength(100)] public string? Barcode { get; set; }
    [StringLength(100)] public string? ManufacturerPartNumber { get; set; }
    public bool AutoGenerate { get; set; } = true;
    public int? PurchaseUnitId { get; set; }
    public int? SalesUnitId { get; set; }
    public List<DesktopAttributeInput> Attributes { get; set; } = [];
    public List<IFormFile> Photos { get; set; } = [];
    public int? PrimaryPhotoIndex { get; set; }
    public ProductSkuCrudService.SkuCreateInput ToInput() => new(Name, AutoGenerate, Barcode, ManufacturerPartNumber,
        PurchaseUnitId, SalesUnitId, Attributes.Select(x => new ProductSkuCrudService.AttributeInput(x.AttributeId, x.Text, x.Number, x.Boolean, x.Date)).ToArray());
}
