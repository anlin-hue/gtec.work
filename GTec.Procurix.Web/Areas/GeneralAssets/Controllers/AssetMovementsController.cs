using System.Security.Claims;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.GeneralAssets.Controllers
{
    [Area("GeneralAssets")]
    [Authorize(Policy = "GeneralAssets.Assets.View")]
    //[Authorize]
    [Route("GeneralAssets/[controller]/[action]")]
    public class AssetMovementsController : Controller
    {
        private const string ItMenuKey = "general_asset_01";
        private const string InventoryMenuKey = "general_asset_02";
        private const string GeneralMenuKey = "general_asset_03";

        private readonly IAssetService _assetService;
        private readonly IGeneralAssetService _generalAssetService;
        private readonly IAssetMovementService _assetMovementService;
        private readonly IAssetInventoryService _assetInventoryService;

        public AssetMovementsController(
            IAssetService assetService,
            IGeneralAssetService generalAssetService,
            IAssetMovementService assetMovementService,
            IAssetInventoryService assetInventoryService)
        {
            _assetService = assetService;
            _generalAssetService = generalAssetService;
            _assetMovementService = assetMovementService;
            _assetInventoryService = assetInventoryService;
        }

        [HttpGet]
        public async Task<IActionResult> Create(
            int assetId,
            int? inventoryItemId,
            string? key,
            CancellationToken cancellationToken)
        {
            AssetInventoryMovementContextDto? inventoryContext = null;
            try
            {
                if (inventoryItemId.HasValue)
                {
                    inventoryContext = await _assetInventoryService.GetDifferenceMovementContextAsync(
                        inventoryItemId.Value,
                        assetId,
                        cancellationToken);
                }

                var asset = await GetAssetAsync(assetId, key, inventoryItemId.HasValue, cancellationToken);
                if (asset == null)
                {
                    TempData["AssetError"] = "找不到指定的資產資料。";
                    return RedirectToAssetIndex(ResolveDomainRoute(key));
                }

                var route = ResolveDomainRoute(asset);
                var model = await _assetMovementService.GetForCreateAsync(assetId, cancellationToken);
                model.InventoryItemId = inventoryItemId;

                if (inventoryContext != null)
                {
                    var movementTypes = await _assetMovementService.GetMovementTypeOptionsAsync(cancellationToken);
                    var requiredMovementType = movementTypes.FirstOrDefault(x =>
                        string.Equals(x.Code, inventoryContext.RequiredMovementTypeCode, StringComparison.OrdinalIgnoreCase))
                        ?? throw new InvalidOperationException("找不到盤點差異所需的資產異動類型。");

                    model.MovementTypeId = requiredMovementType.Id;
                    if (string.Equals(inventoryContext.ResultCode, AssetInventoryResultCodes.EmployeeMismatch, StringComparison.OrdinalIgnoreCase))
                    {
                        model.ToAssignedEmployeeId = inventoryContext.ActualAssignedEmployeeId;
                    }
                    else if (string.Equals(inventoryContext.ResultCode, AssetInventoryResultCodes.LocationMismatch, StringComparison.OrdinalIgnoreCase))
                    {
                        model.ToAssetLocationId = inventoryContext.ActualAssetLocationId;
                    }

                    model.Reason = $"資產盤點差異處理：{AssetInventoryText.ResultName(inventoryContext.ResultCode)}";
                }

                await PopulateViewDataAsync(asset, route, inventoryContext, cancellationToken);
                return View(model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                if (inventoryContext != null)
                {
                    return RedirectToInventoryDifferences(inventoryContext.AssetInventoryId);
                }

                var route = ResolveDomainRoute(key);
                return RedirectToAction("Details", route.ControllerName, new
                {
                    area = "GeneralAssets",
                    id = assetId,
                    key = route.MenuKey
                });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            AssetMovementEditDto model,
            string? key,
            CancellationToken cancellationToken)
        {
            AssetInventoryMovementContextDto? inventoryContext = null;
            if (model.InventoryItemId.HasValue)
            {
                try
                {
                    inventoryContext = await _assetInventoryService.GetDifferenceMovementContextAsync(
                        model.InventoryItemId.Value,
                        model.AssetId,
                        cancellationToken);
                }
                catch (Exception ex)
                {
                    this.AddFormError(ex);
                }
            }

            var asset = await GetAssetAsync(model.AssetId, key, model.InventoryItemId.HasValue, cancellationToken);
            if (asset == null)
            {
                TempData["AssetError"] = "找不到指定的資產資料。";
                return RedirectToAssetIndex(ResolveDomainRoute(key));
            }

            var route = ResolveDomainRoute(asset);

            if (!ModelState.IsValid)
            {
                try
                {
                    await PopulateViewDataAsync(asset, route, inventoryContext, cancellationToken);
                    return View(model);
                }
                catch (Exception ex)
                {
                    this.SetErrorMessage(ex);
                    if (inventoryContext != null)
                    {
                        return RedirectToInventoryDifferences(inventoryContext.AssetInventoryId);
                    }

                    return RedirectToAction("Details", route.ControllerName, new
                    {
                        area = "GeneralAssets",
                        id = model.AssetId,
                        key = route.MenuKey
                    });
                }
            }

            try
            {
                var movementTypes = await _assetMovementService.GetMovementTypeOptionsAsync(cancellationToken);
                var selectedMovementType = movementTypes.FirstOrDefault(x => x.Id == model.MovementTypeId)
                    ?? throw new InvalidOperationException("異動類型不存在或已停用，請重新選擇。");

                if (selectedMovementType.Code is AssetMovementCodes.SendRepair or AssetMovementCodes.RepairComplete)
                {
                    throw new InvalidOperationException("送修與維修完成請由「資產維修管理」執行，以保留完整維修單與操作稽核紀錄。");
                }

                if (selectedMovementType.Code == AssetMovementCodes.Dispose)
                {
                    throw new InvalidOperationException("報廢請由「資產報廢管理」執行，以保留完整報廢申請與操作稽核紀錄。");
                }

                int? linkedInventoryId = null;
                if (inventoryContext != null)
                {
                    linkedInventoryId = inventoryContext.AssetInventoryId;

                    if (!string.Equals(selectedMovementType.Code, inventoryContext.RequiredMovementTypeCode, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"此盤點差異必須執行「{GetRequiredMovementName(inventoryContext.ResultCode)}」異動。");
                    }

                    if (string.Equals(inventoryContext.ResultCode, AssetInventoryResultCodes.EmployeeMismatch, StringComparison.OrdinalIgnoreCase)
                        && model.ToAssignedEmployeeId != inventoryContext.ActualAssignedEmployeeId)
                    {
                        throw new InvalidOperationException("異動後使用人必須與盤點記錄的實際使用人一致。");
                    }

                    if (string.Equals(inventoryContext.ResultCode, AssetInventoryResultCodes.LocationMismatch, StringComparison.OrdinalIgnoreCase)
                        && model.ToAssetLocationId != inventoryContext.ActualAssetLocationId)
                    {
                        throw new InvalidOperationException("異動後所在地點必須與盤點記錄的實際所在地點一致。");
                    }

                    ValidateInventoryMovementDestination(model, asset, inventoryContext);
                }

                var movementId = await _assetMovementService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);

                if (model.InventoryItemId.HasValue && linkedInventoryId.HasValue)
                {
                    await _assetInventoryService.MarkDifferenceResolvedByMovementAsync(
                        model.InventoryItemId.Value,
                        movementId,
                        GetCurrentEmployeeId(),
                        cancellationToken);
                    TempData["AssetSuccess"] = "資產異動已完成，盤點差異已同步標記為處理完成。";
                    return RedirectToInventoryDifferences(linkedInventoryId.Value);
                }

                TempData["AssetSuccess"] = "資產異動已完成，資產目前狀態與異動紀錄已同步更新。";
                return RedirectToAction("Details", route.ControllerName, new
                {
                    area = "GeneralAssets",
                    id = model.AssetId,
                    key = route.MenuKey
                }, "asset-detail-movements-card");
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateViewDataAsync(asset, route, inventoryContext, cancellationToken);
                return View(model);
            }
        }

        private async Task PopulateViewDataAsync(
            AssetDto asset,
            AssetDomainRoute route,
            AssetInventoryMovementContextDto? inventoryContext,
            CancellationToken cancellationToken)
        {
            var options = route.IsGeneral
                ? await _generalAssetService.GetEditOptionsAsync(cancellationToken)
                : await _assetService.GetEditOptionsAsync(cancellationToken);
            var movementTypes = await _assetMovementService.GetMovementTypeOptionsAsync(cancellationToken);
            var allowedMovementTypes = movementTypes
                .Where(x => AssetMovementRules.IsAllowed(x.Code, asset.AssetStatusCode))
                .Where(x => x.Code is not AssetMovementCodes.SendRepair and not AssetMovementCodes.RepairComplete and not AssetMovementCodes.Dispose)
                .Where(x => inventoryContext == null
                            || string.Equals(x.Code, inventoryContext.RequiredMovementTypeCode, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (inventoryContext != null && allowedMovementTypes.Count == 0)
            {
                throw new InvalidOperationException($"資產目前狀態無法執行盤點差異所需的「{GetRequiredMovementName(inventoryContext.ResultCode)}」異動。");
            }

            ViewData["AssetControllerName"] = route.ControllerName;
            ViewData["AssetMenuKey"] = route.MenuKey;
            ViewData["AssetListTitle"] = route.ListTitle;
            ViewBag.Asset = asset;
            ViewBag.AssetControllerName = route.ControllerName;
            ViewBag.AssetMenuKey = route.MenuKey;
            ViewBag.AssetRequestKey = inventoryContext == null ? route.MenuKey : InventoryMenuKey;
            ViewBag.AssetDomainTitle = route.DomainTitle;
            ViewBag.InventoryId = inventoryContext?.AssetInventoryId;
            ViewBag.InventoryDifferenceResultName = inventoryContext == null
                ? null
                : AssetInventoryText.ResultName(inventoryContext.ResultCode);
            ViewBag.MovementTypeOptions = allowedMovementTypes;
            ViewBag.CompanyOptions = ToSelectList(options.Companies, "請選擇異動後公司");
            ViewBag.DepartmentOptions = ToSelectList(options.Departments, "請選擇異動後部門");
            ViewBag.EmployeeOptions = ToSelectList(options.Employees, "請選擇異動後使用人");
            ViewBag.AssetStatusOptions = options.Statuses;
            ViewBag.AssetLocationOptions = ToSelectList(options.Locations, "請選擇異動後地點");
        }

        private async Task<AssetDto?> GetAssetAsync(
            int assetId,
            string? key,
            bool inventoryContext,
            CancellationToken cancellationToken)
        {
            if (string.Equals(key, GeneralMenuKey, StringComparison.OrdinalIgnoreCase))
            {
                return await _generalAssetService.GetByIdAsync(assetId, cancellationToken);
            }

            if (string.Equals(key, ItMenuKey, StringComparison.OrdinalIgnoreCase))
            {
                return await _assetService.GetByIdAsync(assetId, cancellationToken);
            }

            if (inventoryContext || string.Equals(key, InventoryMenuKey, StringComparison.OrdinalIgnoreCase))
            {
                return await _assetService.GetByIdAsync(assetId, cancellationToken)
                       ?? await _generalAssetService.GetByIdAsync(assetId, cancellationToken);
            }

            return await _assetService.GetByIdAsync(assetId, cancellationToken);
        }

        private static AssetDomainRoute ResolveDomainRoute(AssetDto asset)
        {
            return string.Equals(asset.AssetDomainCode, AssetDomainCodes.General, StringComparison.OrdinalIgnoreCase)
                ? new AssetDomainRoute("GeneralAssets", GeneralMenuKey, "總務資產清單", "總務資產", true)
                : new AssetDomainRoute("Assets", ItMenuKey, "電腦資產清單", "電腦資產", false);
        }

        private static AssetDomainRoute ResolveDomainRoute(string? key)
        {
            return string.Equals(key, GeneralMenuKey, StringComparison.OrdinalIgnoreCase)
                ? new AssetDomainRoute("GeneralAssets", GeneralMenuKey, "總務資產清單", "總務資產", true)
                : new AssetDomainRoute("Assets", ItMenuKey, "電腦資產清單", "電腦資產", false);
        }

        private IActionResult RedirectToAssetIndex(AssetDomainRoute route)
            => RedirectToAction("Index", route.ControllerName, new { area = "GeneralAssets", key = route.MenuKey });

        private IActionResult RedirectToInventoryDifferences(int inventoryId)
            => RedirectToAction("Details", "AssetInventories", new
            {
                area = "GeneralAssets",
                id = inventoryId,
                key = InventoryMenuKey
            }, "asset-inventory-differences");

        private static void ValidateInventoryMovementDestination(
            AssetMovementEditDto model,
            AssetDto asset,
            AssetInventoryMovementContextDto inventoryContext)
        {
            if (string.Equals(inventoryContext.ResultCode, AssetInventoryResultCodes.EmployeeMismatch, StringComparison.OrdinalIgnoreCase))
            {
                if (model.ToCompanyId != asset.CompanyId
                    || model.ToDepartmentId != asset.DepartmentId
                    || model.ToAssetLocationId != asset.AssetLocationId)
                {
                    throw new InvalidOperationException("使用人差異處理只能更新使用人，不可同時變更公司、部門或所在地點。");
                }
            }
            else if (string.Equals(inventoryContext.ResultCode, AssetInventoryResultCodes.LocationMismatch, StringComparison.OrdinalIgnoreCase))
            {
                if (model.ToCompanyId != asset.CompanyId
                    || model.ToDepartmentId != asset.DepartmentId
                    || model.ToAssignedEmployeeId != asset.AssignedEmployeeId)
                {
                    throw new InvalidOperationException("所在地點差異處理只能更新所在地點，不可同時變更公司、部門或使用人。");
                }
            }
        }

        private static string GetRequiredMovementName(string resultCode)
            => string.Equals(resultCode, AssetInventoryResultCodes.EmployeeMismatch, StringComparison.OrdinalIgnoreCase)
                ? "使用人異動"
                : "地點調撥";

        private static List<SelectListItem> ToSelectList(IEnumerable<AssetLookupOptionDto> items, string emptyText)
        {
            var result = new List<SelectListItem>
            {
                new() { Value = string.Empty, Text = emptyText }
            };

            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = string.IsNullOrWhiteSpace(x.Code) ? x.Name : $"{x.Code} - {x.Name}"
            }));

            return result;
        }

        private long? GetCurrentEmployeeId()
        {
            var raw = User.FindFirst("EmployeeID")?.Value
                      ?? User.FindFirst("EmployeeId")?.Value
                      ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return long.TryParse(raw, out var employeeId) ? employeeId : null;
        }

        private sealed record AssetDomainRoute(
            string ControllerName,
            string MenuKey,
            string ListTitle,
            string DomainTitle,
            bool IsGeneral);
    }
}
