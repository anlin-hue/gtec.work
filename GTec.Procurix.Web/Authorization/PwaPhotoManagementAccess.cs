using System.Security.Claims;
using GTec.Application.Inventory;
using GTec.Application.Inventory.Lookup;
using Microsoft.AspNetCore.Authorization;

namespace GTec.Procurix.Web.Authorization;

public static class PwaPhotoManagementAccess
{
    public static async Task<IReadOnlyList<string>> AllowedTypesAsync(IAuthorizationService authorization, ClaimsPrincipal user)
    {
        async Task<bool> Allowed(string policy) => (await authorization.AuthorizeAsync(user, policy)).Succeeded;
        var allowed = new List<string>();
        if (await Allowed("Product.Products.View"))
        {
            if (await Allowed("Product.Products.Edit")) allowed.Add("product");
            if (await Allowed("Product.Skus.Photos.Manage")) allowed.Add("sku");
        }
        if (await Allowed(StockLookupPermissions.Use) && await Allowed(WarehouseMaterialPhotoPermissions.Manage))
            allowed.Add("warehouse");
        return allowed;
    }
}
