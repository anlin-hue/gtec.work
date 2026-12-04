using System.Security.Claims;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Inventory;
using Microsoft.AspNetCore.Authorization;
namespace GTec.Procurix.Web.Areas.Pwa.Services;

// Reuses the DB-backed PermissionAuthorizationHandler; never trusts caller-supplied permission flags.
public sealed class CaptureAccessService(IHttpContextAccessor context, IAuthorizationService authorization) : ICaptureAccessService
{
    public async Task<bool> HasAsync(string userId, string permission, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var principal = context.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true || principal.FindFirstValue(ClaimTypes.NameIdentifier) != userId) return false;
        if ((await authorization.AuthorizeAsync(principal, CapturePermissions.Admin)).Succeeded) return true;
        return (await authorization.AuthorizeAsync(principal, permission)).Succeeded;
    }
}
