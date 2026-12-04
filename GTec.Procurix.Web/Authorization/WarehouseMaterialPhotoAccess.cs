using System.Security.Claims;
using GTec.Application.Inventory;
using GTec.Application.Inventory.Lookup;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Authorization;

public sealed class WarehouseMaterialPhotoAccess(IHttpContextAccessor http, IAuthorizationService authorization, ApplicationDbContext db)
    : IWarehouseMaterialPhotoAccess
{
    public async Task<string> RequireAsync(int warehouseId, bool manage, CancellationToken ct)
    {
        var user = http.HttpContext?.User;
        var actor = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user?.Identity?.IsAuthenticated != true || string.IsNullOrEmpty(actor)
            || !(await authorization.AuthorizeAsync(user, StockLookupPermissions.Use)).Succeeded
            || (manage && !(await authorization.AuthorizeAsync(user, WarehouseMaterialPhotoPermissions.Manage)).Succeeded)
            || !await db.Warehouses.AnyAsync(w => w.Id == warehouseId && w.IsActive, ct))
            throw new UnauthorizedAccessException();
        return actor;
    }
}
