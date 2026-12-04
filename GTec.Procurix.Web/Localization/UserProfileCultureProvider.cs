using System.Security.Claims;
using GTec.Application.Localization;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
namespace GTec.Procurix.Web.Localization;

public sealed class UserProfileCultureProvider : RequestCultureProvider
{
    public override async Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated != true) return null;
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id is null) return null;
        var db = context.RequestServices.GetRequiredService<ApplicationDbContext>();
        var preferred = await db.UserProfiles.AsNoTracking().Where(x => x.UserId == id)
            .Select(x => x.PreferredLanguage).SingleOrDefaultAsync(context.RequestAborted);
        var culture = SupportedLanguages.Normalize(preferred);
        return culture is null ? null : new ProviderCultureResult(culture,culture);
    }
}
