using GTec.Domain.Entities;

namespace GTec.Procurix.Web.Areas.Product.Models;

public sealed record CatalogSpec(string Label, string Value, string? Unit = null);
public sealed record CatalogSpecGroup(string Title, IReadOnlyList<CatalogSpec> Values);

public sealed record MaterialCatalogDetailViewModel(
    GTec.Domain.Entities.Product Product,
    ProductSku? SelectedSku,
    string ListUrl,
    IReadOnlyList<ProductMedia> ProductPhotos,
    IReadOnlyList<ProductSkuPhoto> SkuPhotos,
    IReadOnlyList<CatalogSpecGroup> Specifications);
