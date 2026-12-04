using GTec.Application.AgentTools;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GTec.Procurix.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
[Route("Admin/[controller]/[action]")]
public sealed class SearchSourcesController : Controller
{
    private const string GroupName = VendorSearchSourceDefaults.SettingGroup;
    private readonly ApplicationDbContext _db;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    public SearchSourcesController(ApplicationDbContext db) => _db = db;

    [HttpGet]
    [Authorize(Policy = "Admin.SystemSettings.View")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var rows = await _db.SystemSettings.AsNoTracking()
            .Where(x => x.SettingGroup == GroupName)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.SettingName)
            .ToListAsync(cancellationToken);

        return View(new SearchSourceListViewModel
        {
            Sources = rows.Select(x => Deserialize(x.SettingValue)).Where(x => x != null).Cast<VendorSearchSourceDefinition>()
                .OrderBy(x => x.Priority).ThenBy(x => x.Name)
                .Select(ToViewModel).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "Admin.SystemSettings.Edit")]
    public async Task<IActionResult> Create(SearchSourceUpdateViewModel model, CancellationToken cancellationToken)
    {
        var code = NormalizeCode(model.Code);
        if (string.IsNullOrWhiteSpace(code)) ModelState.AddModelError(nameof(model.Code), "Source Code 不可空白。");
        if (!string.IsNullOrWhiteSpace(model.SearchUrl) &&
            (!Uri.TryCreate(model.SearchUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)))
            ModelState.AddModelError(nameof(model.SearchUrl), "搜尋網址必須是有效的 HTTP / HTTPS 網址。");

        var key = SettingKey(code);
        if (await _db.SystemSettings.AsNoTracking().AnyAsync(x => x.SettingKey == key, cancellationToken))
            ModelState.AddModelError(nameof(model.Code), "Source Code 已存在。");

        if (!ModelState.IsValid)
        {
            TempData["SearchSourceError"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage));
            return RedirectToAction(nameof(Index), new { key = "system_config_10" });
        }

        var source = new VendorSearchSourceDefinition
        {
            Code = code, Name = model.Name.Trim(), CountryCode = model.CountryCode.Trim().ToUpperInvariant(), SourceType = model.SourceType.Trim(),
            Industries = string.IsNullOrWhiteSpace(model.Industries) ? string.Empty : model.Industries.Trim(),
            SearchUrl = string.IsNullOrWhiteSpace(model.SearchUrl) ? null : model.SearchUrl.Trim(),
            Adapter = string.IsNullOrWhiteSpace(model.Adapter) ? null : model.Adapter.Trim(), Enabled = model.Enabled, Priority = model.Priority,
            PublicAccess = model.PublicAccess, SupportsKeywordSearch = model.SupportsKeywordSearch, SupportsCompanyLookup = model.SupportsCompanyLookup,
            SupportsProductSearch = model.SupportsProductSearch, SupportsCategorySearch = model.SupportsCategorySearch,
            Remark = string.IsNullOrWhiteSpace(model.Remark) ? null : model.Remark.Trim()
        };

        await _db.Database.ExecuteSqlInterpolatedAsync($@"
INSERT INTO [cfg].[SystemSetting]
    ([SettingGroup], [SettingKey], [SettingName], [SettingValue], [ValueType], [Description],
     [IsEncrypted], [IsSystem], [IsEditable], [SortOrder], [CreatedAt])
VALUES
    ({GroupName}, {key}, {source.Name}, {JsonSerializer.Serialize(source, JsonOptions)},
     {"Json"}, {$"Vendor Discovery Search Source - {source.Name}"},
     {false}, {true}, {true}, {source.Priority}, {DateTime.UtcNow});", cancellationToken);

        TempData["SearchSourceSuccess"] = $"{source.Name} 已新增。";
        return RedirectToAction(nameof(Index), new { key = "system_config_10" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "Admin.SystemSettings.Edit")]
    public async Task<IActionResult> Update(SearchSourceUpdateViewModel model, CancellationToken cancellationToken)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var code = NormalizeCode(model.Code);
        var setting = await _db.SystemSettings.FirstOrDefaultAsync(x => x.SettingGroup == GroupName && x.SettingKey == SettingKey(code), cancellationToken);
        if (setting == null) return NotFound();

        if (!string.IsNullOrWhiteSpace(model.SearchUrl) &&
            (!Uri.TryCreate(model.SearchUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)))
            ModelState.AddModelError(nameof(model.SearchUrl), "搜尋網址必須是有效的 HTTP / HTTPS 網址。");

        if (!ModelState.IsValid)
        {
            TempData["SearchSourceError"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage));
            return RedirectToAction(nameof(Index), new { key = "system_config_10" });
        }

        var current = Deserialize(setting.SettingValue) ?? BuildDefault(code);
        current.Name = model.Name.Trim();
        current.CountryCode = model.CountryCode.Trim().ToUpperInvariant();
        current.SourceType = model.SourceType.Trim();
        current.Industries = string.IsNullOrWhiteSpace(model.Industries) ? string.Empty : model.Industries.Trim();
        current.SearchUrl = string.IsNullOrWhiteSpace(model.SearchUrl) ? null : model.SearchUrl.Trim();
        current.Adapter = string.IsNullOrWhiteSpace(model.Adapter) ? null : model.Adapter.Trim();
        current.Enabled = model.Enabled;
        current.Priority = model.Priority;
        current.PublicAccess = model.PublicAccess;
        current.SupportsKeywordSearch = model.SupportsKeywordSearch;
        current.SupportsCompanyLookup = model.SupportsCompanyLookup;
        current.SupportsProductSearch = model.SupportsProductSearch;
        current.SupportsCategorySearch = model.SupportsCategorySearch;
        current.Remark = string.IsNullOrWhiteSpace(model.Remark) ? null : model.Remark.Trim();

        setting.SettingName = current.Name;
        setting.SettingValue = JsonSerializer.Serialize(current, JsonOptions);
        setting.SortOrder = current.Priority;
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedById = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        await _db.SaveChangesAsync(cancellationToken);

        TempData["SearchSourceSuccess"] = $"{current.Name} 設定已更新。";
        return RedirectToAction(nameof(Index), new { key = "system_config_10" });
    }

    private async Task EnsureDefaultsAsync(CancellationToken ct)
    {
        var existing = (await _db.SystemSettings.AsNoTracking()
            .Where(x => x.SettingGroup == GroupName)
            .Select(x => x.SettingKey)
            .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var source in VendorSearchSourceDefaults.Create())
        {
            var key = SettingKey(source.Code);
            if (existing.Contains(key)) continue;

            await _db.Database.ExecuteSqlInterpolatedAsync($@"
INSERT INTO [cfg].[SystemSetting]
    ([SettingGroup], [SettingKey], [SettingName], [SettingValue], [ValueType], [Description],
     [IsEncrypted], [IsSystem], [IsEditable], [SortOrder], [CreatedAt])
VALUES
    ({GroupName}, {key}, {source.Name}, {JsonSerializer.Serialize(source, JsonOptions)},
     {"Json"}, {$"Vendor Discovery Search Source - {source.Name}"},
     {false}, {true}, {true}, {source.Priority}, {DateTime.UtcNow});", ct);
            existing.Add(key);
        }

        // 603: 598 seeded TEEMA/TMBA/TPCA before their public directory URLs were finalized.
        // Backfill only a blank URL; never overwrite an administrator-customized source URL.
        var directoryDefaults = VendorSearchSourceDefaults.Create()
            .Where(x => x.Code is "TEEMA" or "TMBA" or "TPCA")
            .ToDictionary(x => SettingKey(x.Code), StringComparer.OrdinalIgnoreCase);
        var directoryKeys = directoryDefaults.Keys.ToArray();
        var rowsToBackfill = await _db.SystemSettings
            .Where(x => x.SettingGroup == GroupName && directoryKeys.Contains(x.SettingKey))
            .ToListAsync(ct);
        var changed = false;
        foreach (var row in rowsToBackfill)
        {
            var current = Deserialize(row.SettingValue);
            if (current == null || !string.IsNullOrWhiteSpace(current.SearchUrl)) continue;
            if (!directoryDefaults.TryGetValue(row.SettingKey, out var sourceDefault) || string.IsNullOrWhiteSpace(sourceDefault.SearchUrl)) continue;
            current.SearchUrl = sourceDefault.SearchUrl;
            if (string.IsNullOrWhiteSpace(current.Remark)) current.Remark = sourceDefault.Remark;
            row.SettingValue = JsonSerializer.Serialize(current, JsonOptions);
            row.UpdatedAt = DateTime.UtcNow;
            changed = true;
        }
        if (changed) await _db.SaveChangesAsync(ct);
    }

    private static VendorSearchSourceDefinition? Deserialize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try { return JsonSerializer.Deserialize<VendorSearchSourceDefinition>(value, JsonOptions); } catch { return null; }
    }

    private static SearchSourceItemViewModel ToViewModel(VendorSearchSourceDefinition x) => new()
    {
        Code = x.Code, Name = x.Name, CountryCode = x.CountryCode, SourceType = x.SourceType, Industries = x.Industries,
        SearchUrl = x.SearchUrl, Adapter = x.Adapter, Enabled = x.Enabled, Priority = x.Priority, PublicAccess = x.PublicAccess,
        SupportsKeywordSearch = x.SupportsKeywordSearch, SupportsCompanyLookup = x.SupportsCompanyLookup,
        SupportsProductSearch = x.SupportsProductSearch, SupportsCategorySearch = x.SupportsCategorySearch, Remark = x.Remark
    };

    private static string SettingKey(string code) => $"VendorSearchSource.{NormalizeCode(code)}";
    private static string NormalizeCode(string code) => (code ?? string.Empty).Trim().ToUpperInvariant();
    private static VendorSearchSourceDefinition BuildDefault(string code) => VendorSearchSourceDefaults.Create().FirstOrDefault(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)) ?? new() { Code = code, Name = code };


}
