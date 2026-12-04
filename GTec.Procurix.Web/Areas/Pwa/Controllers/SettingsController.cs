using System.Security.Claims;
using System.Text.Json;
using GTec.Application.Pwa;
using GTec.Procurix.Web.Areas.Pwa.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa")]
[Authorize]
[Route("Pwa/Settings")]
public sealed class SettingsController : Controller
{
    public const string Scope = "PWA";
    public const string BottomNavigationKey = "BottomNavigation.Items";
    private static readonly string[] DefaultItems = ["ANNOUNCEMENTS", "VENDORS", "ISO", "COMPANY_DOCUMENTS", "PROFILE"];

    private readonly IPwaUserUiPreferenceService _preferenceService;
    private readonly IAuthorizationService _authorizationService;

    public SettingsController(IPwaUserUiPreferenceService preferenceService, IAuthorizationService authorizationService)
    {
        _preferenceService = preferenceService;
        _authorizationService = authorizationService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var items = await GetCurrentItemsAsync(cancellationToken);
        return View(new PwaUiSettingsViewModel
        {
            NavigationOptions = await BuildOptionsAsync(),
            Slot1 = items[0],
            Slot2 = items[1],
            Slot3 = items[2],
            Slot4 = items[3],
            Slot5 = items[4]
        });
    }

    [ValidateAntiForgeryToken]
    [HttpPost("Navigation")]
    public async Task<IActionResult> SaveNavigation(PwaUiSettingsViewModel model, CancellationToken cancellationToken)
    {
        var allowedOptions = await BuildOptionsAsync();
        var selectable = allowedOptions.Where(x => x.Enabled).Select(x => x.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var items = new[] { Normalize(model.Slot1), Normalize(model.Slot2), Normalize(model.Slot3), Normalize(model.Slot4), Normalize(model.Slot5) };

        if (items.Any(string.IsNullOrWhiteSpace) || items.Any(x => x.Equals("UNSET", StringComparison.OrdinalIgnoreCase)))
            ModelState.AddModelError(string.Empty, "五個底部捷徑皆須設定完成後才能儲存。");
        else if (items.Any(x => !selectable.Contains(x)))
            ModelState.AddModelError(string.Empty, "選取的導覽項目目前不可使用。");
        if (items.Where(x => !x.Equals("UNSET", StringComparison.OrdinalIgnoreCase))
                 .Distinct(StringComparer.OrdinalIgnoreCase).Count() != items.Count(x => !x.Equals("UNSET", StringComparison.OrdinalIgnoreCase)))
            ModelState.AddModelError(string.Empty, "底部導覽列不可選取重複功能。");

        if (!ModelState.IsValid)
        {
            model.NavigationOptions = allowedOptions;
            return View("Index", model);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Challenge();

        await _preferenceService.SetValueAsync(
            userId,
            Scope,
            BottomNavigationKey,
            "Json",
            JsonSerializer.Serialize(items),
            schemaVersion: 1,
            cancellationToken);

        TempData["PwaSettingsSuccess"] = "底部導覽列設定已儲存。";
        return RedirectToAction(nameof(Index));
    }

    private async Task<string[]> GetCurrentItemsAsync(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return DefaultItems.ToArray();
        var raw = await _preferenceService.GetValueAsync(userId, Scope, BottomNavigationKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(raw)) return DefaultItems.ToArray();
        try
        {
            var values = JsonSerializer.Deserialize<string[]>(raw);
            if (values is { Length: 5 }) return values.Select(Normalize).ToArray();
            if (values is { Length: 4 })
            {
                var migrated = values.Select(Normalize).ToList();
                var extra = DefaultItems.FirstOrDefault(x => !migrated.Contains(x, StringComparer.OrdinalIgnoreCase)) ?? "ISO";
                migrated.Insert(2, extra);
                return migrated.Take(5).ToArray();
            }
            return DefaultItems.ToArray();
        }
        catch
        {
            return DefaultItems.ToArray();
        }
    }

    private async Task<List<PwaNavigationOptionViewModel>> BuildOptionsAsync()
    {
        var result = new List<PwaNavigationOptionViewModel>
        {
            new() { Code = "HOME", Label = "首頁", Icon = "ki-home", Url = "/Pwa/Home" },
            new() { Code = "ANNOUNCEMENTS", Label = "公告", Icon = "ki-notification-status", Url = "/Pwa/Announcements" },
            new() { Code = "MATERIAL_CART", Label = "領料車", Icon = "ki-handcart", Url = "/Pwa/Materials/Cart" },
            new() { Code = "MY_MATERIAL_REQUESTS", Label = "我的領料", Icon = "ki-note-2", Url = "/Pwa/Materials/Mine" },
            new() { Code = "PROFILE", Label = "我的", Icon = "ki-profile-circle", Url = "/Pwa/Profile" }
        };

        if ((await _authorizationService.AuthorizeAsync(User, null, "Masters.Vendors.View")).Succeeded)
            result.Add(new() { Code = "VENDORS", Label = "供應商", Icon = "ki-shop", Url = "/Pwa/Vendors" });

        if ((await _authorizationService.AuthorizeAsync(User, null, "Iso.Library.View")).Succeeded)
            result.Add(new() { Code = "ISO", Label = "ISO", Icon = "ki-document", Url = "/Pwa/Iso?tab=overview" });

        if ((await _authorizationService.AuthorizeAsync(User, null, "Documents.Documents.View")).Succeeded)
            result.Add(new() { Code = "COMPANY_DOCUMENTS", Label = "公司文件", Icon = "ki-files", Url = "/Pwa/CompanyDocuments" });

        // 預留未完成模組；先顯示但不可選，待功能上線後只需切換 Enabled 與 Url。
        result.Add(new() { Code = "MATERIAL", Label = "資材", Icon = "ki-briefcase", Url = "#", Enabled = false });
        result.Add(new() { Code = "ISSUE", Label = "領料", Icon = "ki-document", Url = "#", Enabled = false });
        return result;
    }

    private static string Normalize(string? value) => (value ?? string.Empty).Trim().ToUpperInvariant();
}
