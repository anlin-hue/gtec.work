using System.Security.Claims;
using GTec.Application.Common.Validation;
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
    public class AssetFilesController : Controller
    {
        private const long MaxUploadBytes = 50L * 1024L * 1024L;
        private const string ItMenuKey = "general_asset_01";
        private const string GeneralMenuKey = "general_asset_03";

        private readonly IAssetFileService _assetFileService;
        private readonly IAssetService _assetService;
        private readonly IGeneralAssetService _generalAssetService;

        public AssetFilesController(
            IAssetFileService assetFileService,
            IAssetService assetService,
            IGeneralAssetService generalAssetService)
        {
            _assetFileService = assetFileService;
            _assetService = assetService;
            _generalAssetService = generalAssetService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int assetId, string? key, CancellationToken cancellationToken)
        {
            var route = ResolveRoute(key);
            var asset = await GetAssetAsync(assetId, route, cancellationToken);
            if (asset == null)
            {
                TempData["AssetError"] = "找不到指定的資產資料。";
                return RedirectToAssetIndex(route);
            }

            PopulateAssetNavigation(asset, route);
            ViewBag.Asset = asset;
            var files = await _assetFileService.GetListByAssetIdAsync(assetId, cancellationToken);
            return View(files);
        }

        [HttpGet]
        public async Task<IActionResult> Create(
            int assetId,
            string? fileCategory,
            string? key,
            CancellationToken cancellationToken)
        {
            var route = ResolveRoute(key);
            var asset = await GetAssetAsync(assetId, route, cancellationToken);
            if (asset == null)
            {
                TempData["AssetError"] = "找不到指定的資產資料。";
                return RedirectToAssetIndex(route);
            }

            try
            {
                var model = await _assetFileService.GetForUploadAsync(assetId, fileCategory, cancellationToken);
                PopulateAssetNavigation(asset, route);
                await PopulateFileCategoryViewDataAsync(cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                TempData["AssetError"] = ex.Message;
                return RedirectToAssetIndex(route);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxUploadBytes)]
        public async Task<IActionResult> Create(
            AssetFileUploadDto model,
            IFormFile? uploadFile,
            string? key,
            CancellationToken cancellationToken)
        {
            var route = ResolveRoute(key);
            var asset = await GetAssetAsync(model.AssetId, route, cancellationToken);
            if (asset == null)
            {
                TempData["AssetError"] = "找不到指定的資產資料。";
                return RedirectToAssetIndex(route);
            }

            ValidateUploadFile(uploadFile);
            PopulateAssetNavigation(asset, route);

            if (!ModelState.IsValid)
            {
                PopulateAssetInfo(model, asset);
                await PopulateFileCategoryViewDataAsync(cancellationToken);
                return View(model);
            }

            try
            {
                await using var stream = uploadFile!.OpenReadStream();
                await _assetFileService.UploadAsync(
                    model,
                    stream,
                    uploadFile.FileName,
                    uploadFile.ContentType,
                    uploadFile.Length,
                    GetCurrentUserId(),
                    cancellationToken);

                TempData["AssetSuccess"] = "資產附件已上傳。";
                return RedirectToAction(nameof(Index), new { assetId = model.AssetId, key = route.MenuKey });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                PopulateAssetInfo(model, asset);
                await PopulateFileCategoryViewDataAsync(cancellationToken);
                return View(model);
            }
        }

        [HttpGet("{fileMasterId:int}")]
        public async Task<IActionResult> Download(
            int fileMasterId,
            int? assetId,
            string? key,
            CancellationToken cancellationToken)
        {
            var route = ResolveRoute(key);
            try
            {
                var result = await _assetFileService.DownloadAsync(
                    fileMasterId,
                    GetCurrentUserId(),
                    HttpContext.Connection.RemoteIpAddress?.ToString(),
                    Request.Headers.UserAgent.ToString(),
                    cancellationToken);

                return File(result.Content.ToArray(), result.ContentType, result.FileName);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                if (assetId.HasValue)
                {
                    return RedirectToAction(nameof(Index), new { assetId = assetId.Value, key = route.MenuKey });
                }

                return RedirectToAssetIndex(route);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Delete(
            int assetId,
            int fileMasterId,
            string? key,
            CancellationToken cancellationToken)
        {
            var route = ResolveRoute(key);
            var asset = await GetAssetAsync(assetId, route, cancellationToken);
            if (asset == null)
            {
                TempData["AssetError"] = "找不到指定的資產資料。";
                return RedirectToAssetIndex(route);
            }

            var files = await _assetFileService.GetListByAssetIdAsync(assetId, cancellationToken);
            var file = files.FirstOrDefault(x => x.FileMasterId == fileMasterId);
            if (file == null)
            {
                TempData["AssetError"] = "找不到指定的資產附件。";
                return RedirectToAction(nameof(Index), new { assetId, key = route.MenuKey });
            }

            PopulateAssetNavigation(asset, route);
            ViewBag.Asset = asset;
            return View(file);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(
            int assetId,
            int fileMasterId,
            string? key,
            CancellationToken cancellationToken)
        {
            var route = ResolveRoute(key);
            try
            {
                var asset = await GetAssetAsync(assetId, route, cancellationToken);
                if (asset == null)
                {
                    throw new KeyNotFoundException("找不到指定的資產資料。");
                }

                await _assetFileService.DeleteAsync(assetId, fileMasterId, GetCurrentUserId(), cancellationToken);
                TempData["AssetSuccess"] = "資產附件已刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Index), new { assetId, key = route.MenuKey });
        }

        private async Task<AssetDto?> GetAssetAsync(
            int assetId,
            AssetRouteContext route,
            CancellationToken cancellationToken)
        {
            return route.IsGeneral
                ? await _generalAssetService.GetByIdAsync(assetId, cancellationToken)
                : await _assetService.GetByIdAsync(assetId, cancellationToken);
        }

        private void PopulateAssetNavigation(AssetDto asset, AssetRouteContext route)
        {
            ViewData["AssetControllerName"] = route.ControllerName;
            ViewData["AssetMenuKey"] = route.MenuKey;
            ViewData["AssetListTitle"] = route.ListTitle;
            ViewBag.AssetMenuKey = route.MenuKey;
            ViewBag.Asset = asset;
        }

        private static void PopulateAssetInfo(AssetFileUploadDto model, AssetDto asset)
        {
            model.AssetNo = asset.AssetNo;
            model.AssetName = asset.AssetName;
        }

        private async Task PopulateFileCategoryViewDataAsync(CancellationToken cancellationToken)
        {
            var options = await _assetFileService.GetFileCategoryOptionsAsync(cancellationToken);
            ViewBag.FileCategories = options
                .Where(x => !string.IsNullOrWhiteSpace(x.Code))
                .Select(x => new SelectListItem
                {
                    Value = x.Code,
                    Text = x.Name
                })
                .ToList();
        }

        private void ValidateUploadFile(IFormFile? uploadFile)
        {
            if (uploadFile == null || uploadFile.Length <= 0)
            {
                ModelState.AddModelError("UploadFile", "請選擇要上傳的資產附件。");
                return;
            }

            foreach (var error in FileUploadValidator.Validate(
                         uploadFile.FileName,
                         uploadFile.ContentType,
                         uploadFile.Length,
                         FileUploadValidationPolicy.ProjectDocument,
                         "資產附件"))
            {
                ModelState.AddModelError("UploadFile", error);
            }
        }

        private IActionResult RedirectToAssetIndex(AssetRouteContext route)
            => RedirectToAction("Index", route.ControllerName, new { area = "GeneralAssets", key = route.MenuKey });

        private static AssetRouteContext ResolveRoute(string? key)
        {
            return string.Equals(key, GeneralMenuKey, StringComparison.OrdinalIgnoreCase)
                ? new AssetRouteContext("GeneralAssets", GeneralMenuKey, "總務資產清單", true)
                : new AssetRouteContext("Assets", ItMenuKey, "電腦資產清單", false);
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        private sealed record AssetRouteContext(
            string ControllerName,
            string MenuKey,
            string ListTitle,
            bool IsGeneral);
    }
}
