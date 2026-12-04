using GTec.Infrastructure.Services.Products;

namespace GTec.Procurix.Web.Areas.Product.Models;

public sealed record ProductDeleteViewModel(ProductSkuCrudService.LifecycleReview Review, bool Restore, string? Confirmation, string? Error);
public sealed record DeletedProductRow(int Id, string Code, string Name, string Category, string? Brand, int SkuCount,
    DateTime? DeletedAt, string? DeletedBy, bool IsActive);
public sealed record DeletedProductIndex(IReadOnlyList<DeletedProductRow> Items, string Keyword, int Page, int Pages, int Count)
{
    public const int PageSize = 20;
}
