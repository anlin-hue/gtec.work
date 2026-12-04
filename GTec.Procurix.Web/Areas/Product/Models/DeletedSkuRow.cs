namespace GTec.Procurix.Web.Areas.Product.Models;

public sealed record DeletedSkuRow(int Id, string Code, string? Name, DateTime? DeletedAt, string? DeletedBy, bool IsActive);
