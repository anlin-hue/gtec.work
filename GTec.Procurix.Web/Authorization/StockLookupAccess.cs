using GTec.Application.Inventory.Lookup;
using Microsoft.AspNetCore.Authorization;

namespace GTec.Procurix.Web.Authorization;

public sealed class StockLookupAccess(IHttpContextAccessor http, IAuthorizationService authorization) : IStockLookupAccess
{
    public async Task<bool> RequireMaterialAsync(bool warehouse, CancellationToken ct = default)
    {
        var user = http.HttpContext?.User ?? throw new UnauthorizedAccessException();
        var stock = (await authorization.AuthorizeAsync(user, null, StockLookupPermissions.Use)).Succeeded;
        if (warehouse ? !stock : !(await authorization.AuthorizeAsync(user, null, "Product.Products.View")).Succeeded)
            throw new UnauthorizedAccessException();
        return stock;
    }

    public async Task RequireAsync(CancellationToken ct = default)
    {
        // Request cancellation is handled by the query endpoint / EF operation.
        // Always perform authorization here; cancellation is not an access decision.
        var user = http.HttpContext?.User;
        if (user == null || !(await authorization.AuthorizeAsync(user, null, StockLookupPermissions.Use)).Succeeded)
            throw new UnauthorizedAccessException();
    }
}
