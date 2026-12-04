using System.Security.Claims;
using GTec.Application.Localization;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Controllers;

[AllowAnonymous, Route("Localization/Culture")]
public sealed class CultureController(ApplicationDbContext db,IStringLocalizer<SharedResource> resource) : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Set(string culture,string? returnUrl,CancellationToken ct)
    {
        var selected = SupportedLanguages.Normalize(culture);
        if (selected is null) return BadRequest(resource["Validation.UnsupportedCulture"].Value);
        var id = User.Identity?.IsAuthenticated == true ? User.FindFirstValue(ClaimTypes.NameIdentifier) : null;
        if (id is not null)
        {
            var profile = await db.UserProfiles.SingleOrDefaultAsync(x => x.UserId == id,ct);
            if (profile is not null)
            {
                profile.PreferredLanguage = selected;
                profile.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
            }
        }
        Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(selected)),new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddYears(1), HttpOnly = true, Secure = Request.IsHttps,
                IsEssential = true, SameSite = SameSiteMode.Lax, Path = Request.PathBase.HasValue ? Request.PathBase.Value : "/"
            });
        return LocalRedirect(!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "~/");
    }
}
