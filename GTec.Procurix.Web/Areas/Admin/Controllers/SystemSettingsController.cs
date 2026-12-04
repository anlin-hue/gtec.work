using GTec.Application.Common.Models;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GTec.Procurix.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize]
    [Route("Admin/[controller]/[action]")]
    [Route("Admin/SystemSetting/[action]")]
    public class SystemSettingsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public SystemSettingsController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        [Authorize(Policy = "Admin.SystemSettings.View")]
        public async Task<IActionResult> Index(SystemSettingListFilterViewModel filter, CancellationToken cancellationToken)
        {
            await EnsureDefaultSystemSettingsAsync(cancellationToken);

            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var sortField = (filter.SortField ?? "SettingGroup").Trim();
            if (sortField is not ("SettingGroup" or "SettingKey" or "SettingName" or "SettingValue" or "ValueType" or "IsEditable"))
            {
                sortField = "SettingGroup";
            }

            var sortDescending = string.Equals(filter.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
            filter.SortField = sortField;
            filter.SortDirection = sortDescending ? "desc" : "asc";

            var query = _db.SystemSettings.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.SettingGroup.Contains(keyword) ||
                    x.SettingKey.Contains(keyword) ||
                    x.SettingName.Contains(keyword) ||
                    (x.SettingValue != null && x.SettingValue.Contains(keyword)) ||
                    (x.Description != null && x.Description.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(filter.SettingGroup))
            {
                var group = filter.SettingGroup.Trim();
                query = query.Where(x => x.SettingGroup == group);
            }

            if (filter.IsEditable.HasValue)
            {
                query = query.Where(x => x.IsEditable == filter.IsEditable.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            query = sortField switch
            {
                "SettingKey" => sortDescending
                    ? query.OrderByDescending(x => x.SettingKey).ThenByDescending(x => x.SettingGroup)
                    : query.OrderBy(x => x.SettingKey).ThenBy(x => x.SettingGroup),
                "SettingName" => sortDescending
                    ? query.OrderByDescending(x => x.SettingName).ThenByDescending(x => x.SettingKey)
                    : query.OrderBy(x => x.SettingName).ThenBy(x => x.SettingKey),
                "SettingValue" => sortDescending
                    ? query.OrderByDescending(x => x.SettingValue).ThenByDescending(x => x.SettingKey)
                    : query.OrderBy(x => x.SettingValue).ThenBy(x => x.SettingKey),
                "ValueType" => sortDescending
                    ? query.OrderByDescending(x => x.ValueType).ThenByDescending(x => x.SettingGroup).ThenByDescending(x => x.SettingKey)
                    : query.OrderBy(x => x.ValueType).ThenBy(x => x.SettingGroup).ThenBy(x => x.SettingKey),
                "IsEditable" => sortDescending
                    ? query.OrderByDescending(x => x.IsEditable).ThenByDescending(x => x.SettingGroup).ThenByDescending(x => x.SettingKey)
                    : query.OrderBy(x => x.IsEditable).ThenBy(x => x.SettingGroup).ThenBy(x => x.SettingKey),
                _ => sortDescending
                    ? query.OrderByDescending(x => x.SettingGroup == "VendorDiscovery").ThenByDescending(x => x.SettingGroup).ThenByDescending(x => x.SortOrder).ThenByDescending(x => x.SettingKey)
                    : query.OrderByDescending(x => x.SettingGroup == "VendorDiscovery").ThenBy(x => x.SettingGroup).ThenBy(x => x.SortOrder).ThenBy(x => x.SettingKey)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new SystemSettingListItemViewModel
                {
                    Id = x.Id,
                    SettingGroup = x.SettingGroup,
                    SettingKey = x.SettingKey,
                    SettingName = x.SettingName,
                    SettingValue = x.IsEncrypted ? "********" : x.SettingValue,
                    ValueType = x.ValueType,
                    Description = x.Description,
                    IsEncrypted = x.IsEncrypted,
                    IsSystem = x.IsSystem,
                    IsEditable = x.IsEditable,
                    SortOrder = x.SortOrder,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            ViewBag.Filter = filter;
            ViewBag.GroupOptions = await BuildGroupOptionsAsync(filter.SettingGroup, cancellationToken);

            return View(new PagedResult<SystemSettingListItemViewModel>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Admin.SystemSettings.View")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            await EnsureDefaultSystemSettingsAsync(cancellationToken);

            var setting = await _db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (setting == null)
            {
                TempData["SystemSettingError"] = "找不到指定的系統參數。";
                return RedirectToAction(nameof(Index), new { key = "system_config_04" });
            }

            return View(new SystemSettingDetailsViewModel
            {
                Id = setting.Id,
                SettingGroup = setting.SettingGroup,
                SettingKey = setting.SettingKey,
                SettingName = setting.SettingName,
                SettingValue = setting.IsEncrypted ? "********" : setting.SettingValue,
                ValueType = setting.ValueType,
                Description = setting.Description,
                IsEncrypted = setting.IsEncrypted,
                IsSystem = setting.IsSystem,
                IsEditable = setting.IsEditable,
                SortOrder = setting.SortOrder,
                CreatedAt = setting.CreatedAt,
                UpdatedAt = setting.UpdatedAt,
                UpdatedById = setting.UpdatedById
            });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "Admin.SystemSettings.Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            await EnsureDefaultSystemSettingsAsync(cancellationToken);

            var setting = await _db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (setting == null)
            {
                TempData["SystemSettingError"] = "找不到指定的系統參數。";
                return RedirectToAction(nameof(Index), new { key = "system_config_04" });
            }

            if (!setting.IsEditable)
            {
                TempData["SystemSettingError"] = "此系統參數目前不允許編輯。";
                return RedirectToAction(nameof(Details), new { id, key = "system_config_04" });
            }

            return View(ToEditViewModel(setting));
        }

        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Admin.SystemSettings.Edit")]
        public async Task<IActionResult> Edit(int id, SystemSettingEditViewModel model, CancellationToken cancellationToken)
        {
            if (id != model.Id)
            {
                return BadRequest();
            }

            var setting = await _db.SystemSettings.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (setting == null)
            {
                TempData["SystemSettingError"] = "找不到指定的系統參數。";
                return RedirectToAction(nameof(Index), new { key = "system_config_04" });
            }

            if (!setting.IsEditable)
            {
                TempData["SystemSettingError"] = "此系統參數目前不允許編輯。";
                return RedirectToAction(nameof(Details), new { id, key = "system_config_04" });
            }

            model.SettingGroup = setting.SettingGroup;
            model.SettingKey = setting.SettingKey;
            model.SettingName = setting.SettingName;
            model.ValueType = setting.ValueType;
            model.Description = setting.Description;
            model.IsEncrypted = setting.IsEncrypted;
            model.IsSystem = setting.IsSystem;
            model.IsEditable = setting.IsEditable;
            model.CreatedAt = setting.CreatedAt;
            model.UpdatedAt = setting.UpdatedAt;
            model.ValueTypeOptions = BuildValueTypeOptions(setting.ValueType);

            ValidateSettingValue(model);
            ValidateVendorDiscoverySettings(setting, model.SettingValue);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            setting.SettingValue = NormalizeSettingValue(model.SettingValue, setting.ValueType);
            setting.SortOrder = model.SortOrder;
            setting.UpdatedAt = DateTime.UtcNow;
            setting.UpdatedById = User.FindFirstValue(ClaimTypes.NameIdentifier);

            await _db.SaveChangesAsync(cancellationToken);

            TempData["SystemSettingSuccess"] = string.Equals(setting.SettingGroup, "VendorDiscovery", StringComparison.OrdinalIgnoreCase)
                ? "供應商探索設定已更新；新設定只套用於後續執行的 AGV，歷史結果不重算。"
                : "系統參數已更新。此參數目前僅完成維護畫面，尚未套用到系統功能。";
            return RedirectToAction(nameof(Details), new { id = setting.Id, key = "system_config_04" });
        }

        private static SystemSettingEditViewModel ToEditViewModel(SystemSetting setting)
        {
            return new SystemSettingEditViewModel
            {
                Id = setting.Id,
                SettingGroup = setting.SettingGroup,
                SettingKey = setting.SettingKey,
                SettingName = setting.SettingName,
                SettingValue = setting.IsEncrypted ? string.Empty : setting.SettingValue,
                ValueType = setting.ValueType,
                Description = setting.Description,
                IsEncrypted = setting.IsEncrypted,
                IsSystem = setting.IsSystem,
                IsEditable = setting.IsEditable,
                SortOrder = setting.SortOrder,
                CreatedAt = setting.CreatedAt,
                UpdatedAt = setting.UpdatedAt,
                ValueTypeOptions = BuildValueTypeOptions(setting.ValueType)
            };
        }

        private async Task<List<SelectListItem>> BuildGroupOptionsAsync(string? selectedValue, CancellationToken cancellationToken)
        {
            var groups = await _db.SystemSettings.AsNoTracking()
                .Select(x => x.SettingGroup)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);

            return groups.Select(x => new SelectListItem
            {
                Text = x,
                Value = x,
                Selected = string.Equals(x, selectedValue, StringComparison.OrdinalIgnoreCase)
            }).ToList();
        }

        private static List<SelectListItem> BuildValueTypeOptions(string selectedValue)
        {
            var types = new[] { "String", "Int", "Decimal", "Bool", "Json" };
            return types.Select(x => new SelectListItem
            {
                Text = x,
                Value = x,
                Selected = string.Equals(x, selectedValue, StringComparison.OrdinalIgnoreCase)
            }).ToList();
        }

        private void ValidateSettingValue(SystemSettingEditViewModel model)
        {
            var value = model.SettingValue?.Trim();

            if (string.Equals(model.ValueType, "Bool", StringComparison.OrdinalIgnoreCase))
            {
                if (!bool.TryParse(value, out _))
                {
                    ModelState.AddModelError(nameof(SystemSettingEditViewModel.SettingValue), "Bool 型別僅可輸入 true 或 false。 ");
                }
            }
            else if (string.Equals(model.ValueType, "Int", StringComparison.OrdinalIgnoreCase))
            {
                if (!int.TryParse(value, out _))
                {
                    ModelState.AddModelError(nameof(SystemSettingEditViewModel.SettingValue), "Int 型別必須輸入整數。 ");
                }
            }
            else if (string.Equals(model.ValueType, "Decimal", StringComparison.OrdinalIgnoreCase))
            {
                if (!decimal.TryParse(value, out _))
                {
                    ModelState.AddModelError(nameof(SystemSettingEditViewModel.SettingValue), "Decimal 型別必須輸入數值。 ");
                }
            }
        }

        private static string? NormalizeSettingValue(string? value, string valueType)
        {
            var normalized = value?.Trim();

            if (string.Equals(valueType, "Bool", StringComparison.OrdinalIgnoreCase) && bool.TryParse(normalized, out var boolValue))
            {
                return boolValue ? "true" : "false";
            }

            return normalized;
        }

        private async Task EnsureDefaultSystemSettingsAsync(CancellationToken cancellationToken)
        {
            var existingKeys = await _db.SystemSettings.AsNoTracking()
                .Select(x => x.SettingKey)
                .ToListAsync(cancellationToken);

            var existingKeySet = existingKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var defaults = GetDefaultSystemSettings();
            var missing = defaults.Where(x => !existingKeySet.Contains(x.SettingKey)).ToList();

            if (missing.Count == 0)
            {
                return;
            }

            await _db.SystemSettings.AddRangeAsync(missing, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }

        private static List<SystemSetting> GetDefaultSystemSettings()
        {
            var createdAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            return new List<SystemSetting>
            {
                CreateDefault("System", "System.SiteName", "系統名稱", "GTec Hub 管理系統", "String", "顯示於登入頁、頁面標題或系統識別文字。", 10, createdAt),
                CreateDefault("System", "System.CompanyName", "公司名稱", "吉大工程股份有限公司", "String", "系統所屬公司名稱。", 20, createdAt),
                CreateDefault("System", "System.DefaultCulture", "預設語系", "zh-TW", "String", "系統預設語系。第一版僅作為參數保留，尚未套用。", 30, createdAt),
                CreateDefault("System", "System.TimeZone", "預設時區", "Asia/Taipei", "String", "系統預設時區。第一版僅作為參數保留，尚未套用。", 40, createdAt),
                CreateDefault("Auth", "Auth.AutoCreateUser", "自動建立使用者", "true", "Bool", "Google Workspace 使用者首次登入時，是否自動建立 ASP.NET Identity 使用者。", 110, createdAt),
                CreateDefault("Auth", "Auth.DefaultRole", "新使用者預設角色", "User", "String", "自動建立使用者後預設指派的角色。", 120, createdAt),
                CreateDefault("Auth", "Auth.NewUserDefaultActive", "新使用者預設啟用", "true", "Bool", "自動建立的使用者是否預設啟用。", 130, createdAt),
                CreateDefault("Auth", "Auth.LocalLoginEnabled", "允許 Email 登入", "false", "Bool", "是否允許本機 Email / 密碼登入。", 140, createdAt),
                CreateDefault("Auth", "Auth.ForgotPasswordEnabled", "允許忘記密碼", "false", "Bool", "登入頁是否開放忘記密碼功能。", 150, createdAt),
                CreateDefault("Auth", "Auth.SignUpEnabled", "允許自行註冊", "false", "Bool", "登入頁是否開放自行註冊功能。", 160, createdAt),
                CreateDefault("GoogleWorkspace", "GoogleWorkspace.AutoSyncEnabled", "啟用自動同步", "true", "Bool", "是否啟用 Google Workspace 員工資料自動同步。", 210, createdAt),
                CreateDefault("GoogleWorkspace", "GoogleWorkspace.SyncIntervalHours", "自動同步間隔小時", "24", "Int", "Google Workspace 自動同步間隔。", 220, createdAt),
                CreateDefault("GoogleWorkspace", "GoogleWorkspace.IncludeSuspendedUsers", "包含停用帳號", "true", "Bool", "同步 Google Workspace 使用者時是否包含已停用帳號。", 230, createdAt),
                CreateDefault("Storage", "Storage.SignedUrlExpirationMinutes", "簽署網址有效分鐘", "10", "Int", "Cloud Storage 下載簽署網址有效時間。", 310, createdAt),
                CreateDefault("Storage", "Storage.UploadEnabled", "允許上傳", "true", "Bool", "系統是否允許檔案上傳。", 320, createdAt),
                CreateDefault("Storage", "Storage.DownloadEnabled", "允許下載", "true", "Bool", "系統是否允許檔案下載。", 330, createdAt),
                CreateDefault("Storage", "Storage.MaxUploadSizeMB", "單檔上傳上限 MB", "50", "Int", "單一檔案上傳大小上限。", 340, createdAt),
                CreateDefault("Storage", "Storage.AllowedExtensions", "允許副檔名", "pdf,jpg,jpeg,png,xlsx,docx", "String", "允許上傳的副檔名清單，以逗號分隔。", 350, createdAt),
                CreateDefault("Mail", "Mail.Enabled", "啟用郵件發送", "false", "Bool", "是否啟用系統郵件發送。", 410, createdAt),
                CreateDefault("Mail", "Mail.SenderName", "寄件者名稱", "GTec Hub", "String", "系統郵件寄件者顯示名稱。", 420, createdAt),
                CreateDefault("Mail", "Mail.SenderEmail", "寄件者 Email", "no-reply@gtecsi.com.tw", "String", "系統郵件寄件者 Email。", 430, createdAt),
                CreateDefault("List", "List.DefaultPageSize", "預設每頁筆數", "20", "Int", "清單頁面預設每頁筆數。", 510, createdAt),
                CreateDefault("List", "List.MaxPageSize", "最大每頁筆數", "100", "Int", "清單頁面允許的最大每頁筆數。", 520, createdAt),
                CreateDefault("Project", "Project.ProjectNoLength", "專案編號長度", "6", "Int", "專案編號預設長度。", 610, createdAt),
                CreateDefault("Project", "Project.DefaultCurrencyCode", "專案預設幣別", "TWD", "String", "新增專案時的預設幣別。", 620, createdAt),
                CreateDefault("Project", "Project.AllowManualProjectNo", "允許手動輸入專案編號", "true", "Bool", "新增專案時是否允許手動輸入專案編號。", 630, createdAt),
                CreateDefault("Project", "Project.DeleteMode", "專案刪除模式", "SoftDelete", "String", "專案刪除策略。建議值：SoftDelete / HardDelete。", 640, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.Enabled", "啟用供應商探索", "false", "Bool", "正式環境預設關閉；停用時仍可查看歷史案件與結果。", 4961, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.SpecificationWeight", "規格符合度權重", "40", "Decimal", "固定評分權重；六項權重加總必須為 100。", 4962, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.ExistingVendorWeight", "既有供應商 / 合作紀錄權重", "20", "Decimal", "固定評分權重。", 4963, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.SourceReliabilityWeight", "公開來源可信度權重", "15", "Decimal", "固定評分權重。", 4964, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.QualificationWeight", "調查表 / ISO / 證照完整度權重", "10", "Decimal", "固定評分權重。", 4965, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.ServiceAreaWeight", "地區 / 交貨服務能力權重", "10", "Decimal", "固定評分權重。", 4966, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.BrandAuthorizationWeight", "品牌 / 代理關係權重", "5", "Decimal", "固定評分權重。", 4967, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.RecommendedScoreThreshold", "正式推薦總分門檻", "80", "Decimal", "正式推薦 Total Score 最低門檻。", 4968, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.SpecificationScoreThreshold", "正式推薦規格門檻", "70", "Decimal", "正式推薦 Specification Score 最低門檻。", 4969, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.PartialScoreThreshold", "部分符合門檻", "60", "Decimal", "部分符合區最低總分門檻。", 4970, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.Model", "DeepSeek Model", "deepseek-v4-flash", "String", "新 AGV 執行時保存的 Model Snapshot。", 4971, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.PromptVersion", "Vendor Discovery Prompt Version", "AGV-P001", "String", "新 AGV 使用的業務 Prompt 版本。", 4972, createdAt)
                ,CreateDefault("VendorDiscovery", "VendorDiscovery.SystemPromptVersion", "System Prompt Version", "AGV-S001", "String", "新 AGV 使用的 System Prompt 版本。", 4973, createdAt)
            };
        }

        private void ValidateVendorDiscoverySettings(SystemSetting setting, string? proposedValue)
        {
            if (!string.Equals(setting.SettingGroup, "VendorDiscovery", StringComparison.OrdinalIgnoreCase)) return;
            if (setting.SettingKey.EndsWith("Threshold", StringComparison.OrdinalIgnoreCase))
            {
                if (!decimal.TryParse(proposedValue, out var threshold) || threshold < 0 || threshold > 100)
                    ModelState.AddModelError(nameof(SystemSettingEditViewModel.SettingValue), "門檻必須介於 0 至 100。");
                return;
            }
            var weightKeys = new[] { "VendorDiscovery.SpecificationWeight", "VendorDiscovery.ExistingVendorWeight", "VendorDiscovery.SourceReliabilityWeight", "VendorDiscovery.QualificationWeight", "VendorDiscovery.ServiceAreaWeight", "VendorDiscovery.BrandAuthorizationWeight" };
            if (!weightKeys.Contains(setting.SettingKey, StringComparer.OrdinalIgnoreCase)) return;
            if (!decimal.TryParse(proposedValue, out var weight) || weight < 0 || weight > 100)
                ModelState.AddModelError(nameof(SystemSettingEditViewModel.SettingValue), "權重必須介於 0 至 100；啟動搜尋時系統會驗證六項加總為 100。 ");
        }

        private static SystemSetting CreateDefault(string group, string key, string name, string value, string valueType, string description, int sortOrder, DateTime createdAt)
        {
            return new SystemSetting
            {
                SettingGroup = group,
                SettingKey = key,
                SettingName = name,
                SettingValue = value,
                ValueType = valueType,
                Description = description,
                IsEncrypted = false,
                IsSystem = true,
                IsEditable = true,
                SortOrder = sortOrder,
                CreatedAt = createdAt
            };
        }
    }
}
