using GTec.Domain.Products;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Services.Products;
using GTec.Infrastructure.Services.Common;
using System.Security.Claims;
using GTec.Domain.Entities;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Product.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Product.Controllers;

[Area("Product"), Authorize, Route("Product/[controller]/[action]")]
public sealed partial class ProductsController : Controller
{
    public const string DeletePermission = "Product.Products.Delete";
    private const int ProductImageLimit = 5;

    private IQueryable<ProductMedia> ActiveProductImages(int productId) =>
        _db.ProductMedia.Where(x => x.ProductId == productId && _db.LiveProducts.Any(p => p.Id == x.ProductId) && x.IsActive && x.MediaType == "IMAGE"
            && x.FileMaster.IsActive && x.FileMaster.DeletedAt == null);

    private readonly ApplicationDbContext _db;
    private readonly IFileStorageAppService _fileStorage;
    private readonly ProductSkuCrudService _crud;
    private readonly ProductSkuPhotoService _skuPhotos;
    public ProductsController(ApplicationDbContext db, IFileStorageAppService fileStorage, ProductSkuCrudService crud, ProductSkuPhotoService skuPhotos) { _db = db; _fileStorage = fileStorage; _crud = crud; _skuPhotos = skuPhotos; }

    [HttpGet(Name = "ProductIndex"), HttpGet("/Product/Products"), Authorize(Policy="Product.Products.View")]
    public async Task<IActionResult> Index(string? keyword, int? productTypeId, int? productCategoryId, bool? isActive, int page=1, int pageSize=20, CancellationToken ct=default, int? productBrandId=null)
    {
        page=Math.Max(1,page); pageSize=pageSize is 10 or 20 or 50 or 100 ? pageSize : 20;
        var hasAnyProducts=await _db.LiveProducts.AsNoTracking().AnyAsync(ct);
        var q=_db.LiveProducts.AsNoTracking().Include(x=>x.ProductType).Include(x=>x.ProductCategory).Include(x=>x.ProductBrand).Include(x=>x.BaseUnit).Include(x=>x.InternalProfile).Include(x=>x.CommerceProfile).Include(x => x.Skus.Where(sku => !sku.IsDeleted)).Include(x=>x.Media).AsQueryable();
        if(!string.IsNullOrWhiteSpace(keyword)){var k=keyword.Trim();q=q.Where(x=>x.ProductCode.Contains(k)||x.ProductName.Contains(k)||(x.ModelNumber!=null&&x.ModelNumber.Contains(k))||x.Aliases.Any(a=>a.IsActive&&a.AliasName.Contains(k)));}
        if(productTypeId.HasValue) q=q.Where(x=>x.ProductTypeId==productTypeId);
        if(productCategoryId.HasValue) q=q.Where(x=>x.ProductCategoryId==productCategoryId);
        if(productBrandId.HasValue) q=q.Where(x=>x.ProductBrandId==productBrandId);
        if(isActive.HasValue) q=q.Where(x=>x.IsActive==isActive);
        var total=await q.CountAsync(ct); var pages=Math.Max(1,(int)Math.Ceiling(total/(double)pageSize)); page=Math.Min(page,pages);
        var rows=await q.OrderBy(x=>x.ProductCode).Skip((page-1)*pageSize).Take(pageSize).Select(x=>new ProductListItemViewModel{
            Id=x.Id,ProductCode=x.ProductCode,ProductName=x.ProductName,TypeName=x.ProductType.TypeName,CategoryName=x.ProductCategory.CategoryName,
            BrandName=x.ProductBrand==null?"-":x.ProductBrand.BrandName,UnitName=x.BaseUnit.UnitName,
            DefaultSkuCode=x.Skus.Where(s=>s.IsDefault).Select(s=>s.SkuCode).FirstOrDefault()??"-",
            SkuCount = x.Skus.Count(),
            IsStockItem=x.InternalProfile!=null&&x.InternalProfile.IsStockItem,IsAssetItem=x.InternalProfile!=null&&x.InternalProfile.IsAssetItem,
            IsPublished=x.CommerceProfile!=null&&x.CommerceProfile.IsPublished,IsActive=x.IsActive,
            PrimaryMediaId=x.Media.Where(m=>m.IsActive&&m.MediaType=="IMAGE"&&m.FileMaster.IsActive&&m.FileMaster.DeletedAt==null)
                .OrderByDescending(m => m.IsPrimary).ThenBy(m => m.SortOrder).ThenBy(m => m.Id)
                .Select(m => (long?)m.Id).FirstOrDefault()}).ToListAsync(ct);
        ViewBag.Keyword=keyword??"";ViewBag.ProductTypeId=productTypeId;ViewBag.ProductCategoryId=productCategoryId;ViewBag.IsActive=isActive;ViewBag.Page=page;ViewBag.PageSize=pageSize;ViewBag.TotalCount=total;ViewBag.TotalPages=pages;ViewBag.HasAnyProducts=hasAnyProducts;
        ViewBag.Types=await _db.ProductTypes.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.SortOrder).Select(x=>new SelectListItem(x.TypeName,x.Id.ToString())).ToListAsync(ct);
        ViewBag.Categories=await _db.ProductCategories.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.SortOrder).Select(x=>new SelectListItem(x.CategoryName,x.Id.ToString())).ToListAsync(ct);
        ViewBag.ProductBrandId = productBrandId;
        ViewBag.Brands = await _db.ProductBrands.AsNoTracking().OrderBy(x => x.BrandName)
            .Select(x => new SelectListItem(x.BrandName, x.Id.ToString())).ToListAsync(ct);
        ViewData["ProductListUrl"] = Url.RouteUrl("ProductIndex", new { keyword, productTypeId, productCategoryId, productBrandId, isActive, page, pageSize });
        return View(rows);
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, Authorize(Policy="Product.Products.Edit")]
    [RequestSizeLimit(220L * 1024L * 1024L)]
    [RequestFormLimits(MultipartBodyLengthLimit = 220L * 1024L * 1024L)]
    public async Task<IActionResult> UploadMedia(int id, List<IFormFile> files, string? title,
        [FromServices] ICloudStorageService storage, [FromServices] ILogger<ProductsController> logger, CancellationToken ct)
        => await UploadProductMediaAsync(id, files, title, storage, logger, ct);

    private async Task<IActionResult> UploadProductMediaAsync(int id, List<IFormFile> files, string? title,
        ICloudStorageService storage, ILogger<ProductsController> logger, CancellationToken ct, Guid? captureUploadId = null)
    {
        if (!await _db.LiveProducts.AnyAsync(x => x.Id == id, ct)) return NotFound();
        if (files == null || files.Count == 0) return Reject("請至少選擇一個照片或影片檔案。");
        if (files.Count > 20) return Reject("單次最多上傳 20 個檔案。");

        var allowedImage = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
        var allowedVideo = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mov", ".webm" };
        var uploads = new List<(IFormFile File, bool IsImage)>();
        foreach (var file in files)
        {
            var extension = Path.GetExtension(file.FileName);
            var isImage = allowedImage.Contains(extension);
            var isVideo = allowedVideo.Contains(extension);
            var limit = (isVideo ? 200L : 20L) * 1024 * 1024;
            if ((!isImage && !isVideo) || file.Length <= 0 || file.Length > limit)
                return Reject($"{file.FileName} 格式或容量不符合規定。照片限 20 MB，影片限 200 MB。");
            uploads.Add((file, isImage));
        }

        if (captureUploadId.HasValue && (files.Count != 1 || !uploads[0].IsImage ||
            !await IsCaptureImageAsync(files[0], ct)))
            return Reject("照片內容與檔案格式不符。");

        var imageCount = uploads.Count(x => x.IsImage);
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(_db, $"ProductMedia.{id}", ct);
        if (!await _db.LiveProducts.AnyAsync(x => x.Id == id, ct)) return NotFound();
        if (captureUploadId.HasValue)
        {
            var receipt = await _db.ProductMedia.Where(x => x.ProductId == id && x.CaptureUploadId == captureUploadId &&
                x.CreatedById == userId).Select(x => (long?)x.Id).SingleOrDefaultAsync(ct);
            if (receipt.HasValue) return Json(new { id = receipt.Value });
            if (!await _db.LiveProducts.AnyAsync(x => x.Id == id && x.IsActive, ct))
                return StatusCode(423, new { message = "物料已停用，無法新增照片。" });
        }
        if (imageCount > 0 && await ActiveProductImages(id).CountAsync(ct) + imageCount > ProductImageLimit)
            return Reject($"物料共用照片最多 {ProductImageLimit} 張，本次檔案未上傳。");

        var media = _db.ProductMedia.Where(x => x.ProductId == id);
        var next = await media.Select(x => (int?)x.SortOrder).MaxAsync(ct) ?? 0;
        var hasPrimary = await media.AnyAsync(x => x.IsActive && x.IsPrimary, ct);
        if (captureUploadId.HasValue && hasPrimary && !await ActiveProductImages(id).AnyAsync(x => x.IsPrimary, ct))
        {
            await media.Where(x => x.IsPrimary).ExecuteUpdateAsync(x => x.SetProperty(y => y.IsPrimary, false), ct);
            hasPrimary = false;
        }
        var storedObjects = new List<string>();
        ProductMedia? captured = null;
        try
        {
            foreach (var (file, isImage) in uploads)
            {
                await using var stream = file.OpenReadStream();
                var upload = await _fileStorage.UploadAsync(new FileUploadRequestDto
                {
                    Content = stream, OriginalFileName = file.FileName, DisplayName = string.IsNullOrWhiteSpace(title) ? file.FileName : title,
                    ContentType = file.ContentType, FileSizeBytes = file.Length, Prefix = "products/media/",
                    ModuleCode = "PRODUCT", ReferenceType = "PRODUCT", ReferenceId = id.ToString(),
                    FileCategory = isImage ? "photos" : "videos", Description = title, AccessScope = "INTERNAL",
                    IsPublic = false, IsDownloadable = true, SortOrder = ++next, UserId = userId
                }, ct);
                storedObjects.Add(upload.ObjectName);
                var photo = new ProductMedia
                {
                    ProductId = id, FileMasterId = upload.FileMasterId, MediaType = isImage ? "IMAGE" : "VIDEO",
                    Title = captureUploadId.HasValue ? title : string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(file.FileName) : title.Trim(),
                    IsPrimary = !hasPrimary, SortOrder = next, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedById = userId,
                    CaptureUploadId = captureUploadId
                };
                _db.ProductMedia.Add(photo);
                if (captureUploadId.HasValue) captured = photo;
                hasPrimary = true;
            }

            await _db.SaveChangesAsync(ct);
            if (captured != null)
            {
                await _crud.AuditAsync("CapturePhotoUpload", "Product", id, userId!, null,
                    new { captured.Id, captured.FileMasterId, captured.Title, captured.IsPrimary, captured.SortOrder }, null, ct);
                await _db.SaveChangesAsync(ct);
            }
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            foreach (var objectName in storedObjects)
            {
                try { await storage.DeleteAsync(objectName, CancellationToken.None); }
                catch (Exception ex) { logger.LogWarning(ex, "Unable to clean up rolled-back product media {ObjectName}", objectName); }
            }
            throw;
        }

        await transaction.CommitAsync(ct);
        if (captured != null) return Json(new { id = captured.Id });
        if (WantsMediaJson()) return Json(new { message = "物料照片／影片上傳完成。" });
        TempData["ProductSuccess"] = "品項照片／影片上傳完成。";
        return ProductMediaEditor(id);

        IActionResult Reject(string message)
        {
            if (captureUploadId.HasValue || WantsMediaJson()) return BadRequest(new { message });
            TempData["ProductError"] = message;
            return ProductMediaEditor(id);
        }
    }

    [HttpGet("{mediaId:long}"), Authorize(Policy="Product.Products.View")]
    public async Task<IActionResult> Media(long mediaId,CancellationToken ct)
    {
        var media=await _db.ProductMedia.AsNoTracking().Include(x=>x.FileMaster).FirstOrDefaultAsync(x=>x.Id==mediaId&&x.IsActive&&_db.LiveProducts.Any(p=>p.Id==x.ProductId)&&x.FileMaster.IsActive,ct); if(media==null)return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        var file = await _fileStorage.TryReadAsync(media.FileMaster.ObjectName, ct);
        return file == null ? NotFound() : File(file.Content, file.ContentType, enableRangeProcessing: true);
    }

    [HttpPost("{mediaId:long}"), ValidateAntiForgeryToken, Authorize(Policy="Product.Products.Edit")]
    public async Task<IActionResult> SetPrimaryMedia(long mediaId,CancellationToken ct)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var media=await _db.ProductMedia.FirstOrDefaultAsync(x=>x.Id==mediaId&&x.IsActive&&_db.LiveProducts.Any(p=>p.Id==x.ProductId),ct); if(media==null)return NotFound();
        await _db.ProductMedia.Where(x=>x.ProductId==media.ProductId&&x.IsPrimary).ExecuteUpdateAsync(x=>x.SetProperty(y=>y.IsPrimary,false),ct);
        media.IsPrimary=true;media.UpdatedAt=DateTime.UtcNow;media.UpdatedById=User.FindFirstValue(ClaimTypes.NameIdentifier);await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        if (WantsMediaJson()) return Json(new { message = "主要媒體已更新。" });
        TempData["ProductSuccess"]="主要媒體已更新。";return ProductMediaEditor(media.ProductId);
    }

    [HttpPost("{mediaId:long}"), ValidateAntiForgeryToken, Authorize(Policy="Product.Products.Edit")]
    public async Task<IActionResult> MoveMedia(long mediaId,int direction,long[]? order,CancellationToken ct)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var media=await _db.ProductMedia.FirstOrDefaultAsync(x=>x.Id==mediaId&&x.IsActive&&_db.LiveProducts.Any(p=>p.Id==x.ProductId),ct);if(media==null)return NotFound();
        if (order is { Length: > 0 })
        {
            var active = await _db.ProductMedia.Where(x => x.ProductId == media.ProductId && x.IsActive).ToListAsync(ct);
            if (!order.Order().SequenceEqual(active.Select(x => x.Id).Order()))
                return BadRequest(new { message = "照片清單已變更，請重新載入。" });
            var byId = active.ToDictionary(x => x.Id);
            for (var index = 0; index < order.Length; index++)
                byId[order[index]].SortOrder = index + 1;
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Json(new { message = "媒體排序已更新。" });
        }
        var other=direction<0?await _db.ProductMedia.Where(x=>x.ProductId==media.ProductId&&x.IsActive&&x.SortOrder<media.SortOrder).OrderByDescending(x=>x.SortOrder).FirstOrDefaultAsync(ct):await _db.ProductMedia.Where(x=>x.ProductId==media.ProductId&&x.IsActive&&x.SortOrder>media.SortOrder).OrderBy(x=>x.SortOrder).FirstOrDefaultAsync(ct);
        if(other!=null){(media.SortOrder,other.SortOrder)=(other.SortOrder,media.SortOrder);await _db.SaveChangesAsync(ct);}
        await transaction.CommitAsync(ct);
        if (WantsMediaJson()) return Json(new { message = "媒體排序已更新。" });
        return ProductMediaEditor(media.ProductId);
    }

    [HttpPost("{mediaId:long}"), ValidateAntiForgeryToken, Authorize(Policy="Product.Products.Edit")]
    public async Task<IActionResult> DeleteMedia(long mediaId,CancellationToken ct)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var media=await _db.ProductMedia.Include(x=>x.FileMaster).FirstOrDefaultAsync(x=>x.Id==mediaId&&x.IsActive&&_db.LiveProducts.Any(p=>p.Id==x.ProductId),ct);if(media==null)return NotFound(); var productId=media.ProductId;var wasPrimary=media.IsPrimary;
        media.IsActive=false;media.IsPrimary=false;media.UpdatedAt=DateTime.UtcNow;media.UpdatedById=User.FindFirstValue(ClaimTypes.NameIdentifier);media.FileMaster.IsActive=false;media.FileMaster.DeletedAt=DateTime.UtcNow;media.FileMaster.DeletedById=media.UpdatedById;await _db.SaveChangesAsync(ct);
        if(wasPrimary){var next=await _db.ProductMedia.Where(x=>x.ProductId==productId&&x.IsActive).OrderBy(x=>x.SortOrder).FirstOrDefaultAsync(ct);if(next!=null){next.IsPrimary=true;await _db.SaveChangesAsync(ct);}}
        await transaction.CommitAsync(ct);
        if (WantsMediaJson()) return Json(new { message = "媒體已刪除。" });
        TempData["ProductSuccess"]="媒體已刪除。";return ProductMediaEditor(productId);
    }

    private bool WantsMediaJson() => Request.Headers.Accept.ToString() == "application/json";

    private IActionResult ProductMediaEditor(int id) =>
        RedirectToAction(nameof(Edit), null, new { id }, "master-media");

    [HttpGet("{skuId:int}"), Authorize(Policy="Product.Products.View")]
    public async Task<IActionResult> SkuDetails(int skuId,CancellationToken ct)
    {
        var sku=await _db.LiveProductSkus.AsNoTracking().Include(x=>x.Product).FirstOrDefaultAsync(x=>x.Id==skuId,ct);if(sku==null)return NotFound();
        var m=new ProductSkuEditViewModel{Id=sku.Id,ProductId=sku.ProductId,ProductCode=sku.Product.ProductCode,ProductName=sku.Product.ProductName,SkuCode=sku.SkuCode,SkuName=sku.SkuName??string.Empty,Barcode=sku.Barcode,ManufacturerPartNumber=sku.ManufacturerPartNumber,BaseUnitId=sku.BaseUnitId,PurchaseUnitId=sku.PurchaseUnitId,SalesUnitId=sku.SalesUnitId,IsDefault=sku.IsDefault,IsActive=sku.IsActive};await SkuOptions(m,ct);
        var photos = await _db.Set<ProductSkuPhoto>().AsNoTracking().Where(x => x.ProductSkuId == skuId && x.IsActive)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct);
        ViewData["SkuReadGallery"] = (sku, (IReadOnlyList<ProductSkuPhoto>)photos, sku.Product.IsActive);
        return View(m);
    }


    [HttpPost("{skuId:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Skus.Status")]
    public async Task<IActionResult> SetDefaultSku(int skuId,CancellationToken ct)
    {
        return await ImmediateAsync(() => _crud.SetDefaultAsync(skuId, Actor, ct));
    }

    [HttpPost("{skuId:int}"), ValidateAntiForgeryToken, ProductPermission("Product.Skus.Status")]
    public async Task<IActionResult> ToggleSkuActive(int skuId,CancellationToken ct)
    {
        var sku = await _db.LiveProductSkus.AsNoTracking().SingleOrDefaultAsync(x => x.Id == skuId, ct);
        if (sku == null) return NotFound();
        return await ImmediateAsync(() => _crud.ChangeStatusAsync(skuId, true, !sku.IsActive, Actor, ct));
    }

    [HttpGet, Authorize(Policy = "Product.Products.Create")]
    public Task<IActionResult> Create(CancellationToken ct) => CreateViewAsync(new(), ct);

    [HttpGet, Authorize(Policy = "Product.Products.Create")]
    public async Task<IActionResult> CreateCandidates(string? productName, int productCategoryId, int? productBrandId, string? modelNumber, CancellationToken ct)
    {
        var name = N(productName);
        var model = N(modelNumber);
        if (name is null || name.Length > 200 || model?.Length > 100)
            return Json(Array.Empty<ProductCreateCandidate>());

        return Json(await SimilarProducts(name, productCategoryId, productBrandId, model, ct));
    }

    [HttpPost, ValidateAntiForgeryToken, SkipStatusCodePages, Authorize(Policy = "Product.Products.Create")]
    [RequestSizeLimit(55L * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 55L * 1024 * 1024)]
    public async Task<IActionResult> Create(ProductEditViewModel input, [FromServices] ICloudStorageService storage,
        [FromServices] ILogger<ProductsController> logger, CancellationToken ct)
    {
        var photos = await ValidateCreatePhotosAsync(input.Photos, input.PrimaryPhotoIndex, ct);
        if (!ModelState.IsValid) return await CreateViewAsync(input, ct);

        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(_db, "Product", ct);

        var name = N(input.ProductName)!;
        var model = N(input.ModelNumber);
        var category = await _db.ProductCategories.AsNoTracking()
            .Include(x => x.ProductType)
            .SingleOrDefaultAsync(x => x.Id == input.ProductCategoryId && x.IsActive && x.ProductType.IsActive, ct);
        if (category is null)
        {
            ModelState.AddModelError(nameof(input.ProductCategoryId), "請選擇有效的物料分類。");
            return await CreateViewAsync(input, ct);
        }
        input.ProductTypeId = category.ProductTypeId;
        input.IsStockItem = category.ProductType.AllowsStock;

        var duplicate = await MatchingProducts(name, category.Id, input.ProductBrandId, model)
            .OrderBy(x => x.IsDeleted).ThenBy(x => x.Id).Select(x => new ProductCreateCandidate(x.Id, x.ProductCode, x.ProductName, true, x.IsDeleted))
            .FirstOrDefaultAsync(ct);
        if (duplicate is not null)
        {
            ModelState.AddModelError(nameof(input.ProductName), duplicate.IsDeleted ? "已存在完全相同的已刪除物料，請聯絡物料管理者檢查並復原。" : "已存在完全相同的物料。");
            ViewData["CreateCandidates"] = new[] { duplicate };
            return await CreateViewAsync(input, ct);
        }

        string code;
        try { code = await PreviewProductCodeAsync(category.Id, ct); }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(input.ProductCategoryId), ex.Message);
            return await CreateViewAsync(input, ct);
        }

        await Validate(input, code, ct);
        if (!ModelState.IsValid) return await CreateViewAsync(input, ct);

        var now = DateTime.UtcNow;
        var p = new GTec.Domain.Entities.Product
        {
            ProductCode = code, ProductName = name, ProductTypeId = category.ProductTypeId,
            ProductCategoryId = category.Id, ProductBrandId = input.ProductBrandId, BaseUnitId = input.BaseUnitId,
            ModelNumber = model, ManufacturerPartNumber = N(input.ManufacturerPartNumber),
            ShortDescription = N(input.ShortDescription), Description = N(input.Description),
            SpecificationSummary = N(input.SpecificationSummary), IsActive = true, CreatedAt = now, CreatedBy = Actor,
            InternalProfile = new ProductInternalProfile
            {
                IsPurchasable = input.IsPurchasable, IsStockItem = input.IsStockItem, IsAssetItem = input.IsAssetItem,
                IsSerialManaged = input.IsSerialManaged, IsBatchManaged = input.IsBatchManaged,
                SafetyStockLevel = input.SafetyStockLevel, StandardCost = input.StandardCost, CreatedAt = now
            },
            CommerceProfile = new ProductCommerceProfile
            {
                IsSellable = input.IsSellable, IsPublished = input.IsPublished, Slug = N(input.Slug),
                ReferencePrice = input.ReferencePrice, DisplayOrder = input.DisplayOrder,
                PublishedAt = input.IsPublished ? now : null, CreatedAt = now
            }
        };
        var storedObjects = new List<string>();
        try
        {
            _db.Products.Add(p);
            await _db.SaveChangesAsync(ct);
            try
            {
                await _crud.SaveReceiveAttributesAsync(p.Id, null, input.Attributes
                    .Select(x => new ProductSkuCrudService.AttributeInput(x.AttributeId, x.Text, x.Number, x.Boolean, x.Date))
                    .ToArray(), Actor, ct);
            }
            catch (InvalidOperationException ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                await transaction.DisposeAsync();
                _db.ChangeTracker.Clear();
                ModelState.AddModelError(nameof(input.Attributes), ex.Message);
                return await CreateViewAsync(input, ct);
            }

            await SaveCreatePhotosAsync(p.Id, photos, input.PrimaryPhotoIndex ?? 0, storedObjects, ct);
            await _crud.AuditAsync("Create", "Product", p.Id, Actor, null, new
            {
                p.Id, p.ProductCode, p.ProductName, p.ProductCategoryId, p.ProductBrandId, p.ModelNumber,
                p.BaseUnitId, p.IsActive, p.CreatedAt, PhotoCount = photos.Count
            }, null, ct);
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception error)
        {
            if (error is FileStorageCompensationException uploadError) storedObjects.Add(uploadError.ObjectName);
            await CompensateCreatePhotosAsync(transaction, storage, storedObjects, logger);
            if (error is OperationCanceledException || photos.Count == 0) throw;
            logger.LogError(error, "Product create with photos failed. Trace {TraceId}", HttpContext.TraceIdentifier);
            _db.ChangeTracker.Clear();
            ModelState.AddModelError(nameof(input.Photos), "物料與照片未能完成儲存，請確認物料清單後再試。");
            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return await CreateViewAsync(input, ct);
        }
        TempData["ProductCreateSuccess"] = "物料新增成功。";
        return RedirectToAction(nameof(Details), new { id = p.Id });
    }

    [HttpGet, Authorize(Policy = "Product.Products.Create")]
    public async Task<IActionResult> CreateAttributePicker(string? keyword, CancellationToken ct)
    {
        var term = keyword?.Trim() ?? "";
        return Json(await _db.ProductAttributes.AsNoTracking().Where(x => x.IsActive && x.AttributeName.Contains(term))
            .OrderBy(x => x.AttributeName).Take(50).Select(x => new { id = x.Id, text = x.AttributeName }).ToListAsync(ct));
    }

    private IQueryable<GTec.Domain.Entities.Product> MatchingProducts(string name, int categoryId, int? brandId, string? model) =>
        _db.Products.AsNoTracking().Where(x => x.ProductName.Trim() == name && x.ProductCategoryId == categoryId &&
            x.ProductBrandId == brandId && (x.ModelNumber ?? "").Trim() == (model ?? ""));

    private async Task<ProductCreateCandidate[]> SimilarProducts(string name, int categoryId, int? brandId, string? model, CancellationToken ct)
    {
        var matches = MatchingProducts(name, categoryId, brandId, model).Select(x => x.Id);
        var rows = await _db.Products.AsNoTracking()
            .Where(x => matches.Contains(x.Id) || (!x.IsDeleted && ( x.ProductName.Contains(name) || name.Contains(x.ProductName.Trim()) ||
                (model != null && x.ModelNumber != null && x.ModelNumber.Trim() == model))))
            .Select(x => new { x.Id, x.ProductCode, x.ProductName, x.IsDeleted, Exact = matches.Contains(x.Id) })
            .OrderByDescending(x => x.Exact).ThenBy(x => x.ProductCode).Take(10).ToArrayAsync(ct);
        return rows.Select(x => new ProductCreateCandidate(x.Id, x.ProductCode, x.ProductName, x.Exact, x.IsDeleted)).ToArray();
    }

    private async Task<IActionResult> CreateViewAsync(ProductEditViewModel input, CancellationToken ct)
    {
        await Options(input, ct);
        ViewData["CreateAttributes"] = new ProductSkuDesktopViewModel
        {
            Attributes = input.Attributes,
            AttributeMasters = await _db.ProductAttributes.AsNoTracking().Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct)
        };
        return View("Create", input);
    }

    [HttpPost("{id:int}"),ValidateAntiForgeryToken,ProductPermission("Product.Products.Status")]
    public async Task<IActionResult> ToggleActive(int id, CancellationToken ct)
    {
        var product = await _db.LiveProducts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (product == null) return NotFound();
        return await ImmediateAsync(() => _crud.ChangeStatusAsync(id, false, !product.IsActive, Actor, ct));
    }


    [HttpGet, Authorize(Policy="Product.Products.Edit")]
    public async Task<IActionResult> GenerateProductCode(int productCategoryId, CancellationToken ct)
    {
        try { return Json(new { productCode = await PreviewProductCodeAsync(productCategoryId, ct), message = "" }); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }
    private Task<string> PreviewProductCodeAsync(int productCategoryId, CancellationToken ct) =>
        ProductSkuCodeGenerator.NextProductCodeAsync(_db, productCategoryId, ct);

    [HttpGet, Authorize(Policy="Product.Products.View")]
    public async Task<IActionResult> SkuIndex(int productId, CancellationToken ct)
    {
        var product=await _db.LiveProducts.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==productId,ct);
        if(product==null)return NotFound();
        ViewBag.Product=product;
        var authorization = HttpContext.RequestServices.GetRequiredService<IAuthorizationService>();
        if ((await authorization.AuthorizeAsync(User, SkuDeletePermission)).Succeeded)
        {
            ViewBag.DeletedSkus = await _db.ProductSkus.AsNoTracking().Where(x => x.ProductId == productId && x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt).Select(x => new DeletedSkuRow(x.Id, x.SkuCode, x.SkuName,
                    x.DeletedAt, _db.Users.Where(u => u.Id == x.DeletedBy).Select(u => u.UserName).FirstOrDefault() ?? x.DeletedBy,
                    x.IsActive)).ToListAsync(ct);
        }
        var rows=await _db.LiveProductSkus.AsNoTracking().Where(x=>x.ProductId==productId)
            .Include(x=>x.BaseUnit).Include(x=>x.PurchaseUnit).Include(x=>x.SalesUnit)
            .OrderByDescending(x=>x.IsDefault).ThenBy(x=>x.SkuCode).ToListAsync(ct);
        return View(rows);
    }



    [HttpGet("{skuId:int}"), ProductPermission("Product.Skus.Vendors.Manage")]
    public async Task<IActionResult> SkuVendors(int skuId, CancellationToken ct)
    {
        // R06 legacy entry: one vendor-management workflow only.
        return Redirect("/Product/Products/EditSku/" + skuId + "#master-vendors");
    }

    [HttpGet("{skuId:int}"), ProductPermission("Product.Skus.Vendors.Manage")]
    public async Task<IActionResult> CreateSkuVendor(int skuId,CancellationToken ct)
    {
        // R06 legacy entry: one vendor-management workflow only.
        return Redirect("/Product/Products/EditSku/" + skuId + "#master-vendors");
    }

    [HttpPost("{skuId:int}"),ValidateAntiForgeryToken,ProductPermission("Product.Skus.Vendors.Manage")]
    public async Task<IActionResult> CreateSkuVendor(int skuId,ProductSkuVendorEditViewModel m,CancellationToken ct)
    {
        // R06 legacy entry: one vendor-management workflow only.
        return Redirect("/Product/Products/EditSku/" + skuId + "#master-vendors");
    }

    [HttpGet("{id:long}"),ProductPermission("Product.Skus.Vendors.Manage")]
    public async Task<IActionResult> EditSkuVendor(long id,CancellationToken ct)
    {
        // R06 legacy entry: one vendor-management workflow only.
        var relation = await _db.ProductSkuVendors.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && _db.LiveProductSkus.Any(s => s.Id == x.ProductSkuId), ct);
        return relation == null ? NotFound() : Redirect("/Product/Products/EditSku/" + relation.ProductSkuId + "#master-vendors");
    }

    [HttpPost("{id:long}"),ValidateAntiForgeryToken,ProductPermission("Product.Skus.Vendors.Manage")]
    public async Task<IActionResult> EditSkuVendor(long id,ProductSkuVendorEditViewModel m,CancellationToken ct)
    {
        // R06 legacy entry: one vendor-management workflow only.
        var relation = await _db.ProductSkuVendors.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && _db.LiveProductSkus.Any(s => s.Id == x.ProductSkuId), ct);
        return relation == null ? NotFound() : Redirect("/Product/Products/EditSku/" + relation.ProductSkuId + "#master-vendors");
    }

    [HttpPost("{id:long}"),ValidateAntiForgeryToken,ProductPermission("Product.Skus.Vendors.Manage")]
    public async Task<IActionResult> ToggleSkuVendorActive(long id,CancellationToken ct)
    {
        var row = await _db.ProductSkuVendors.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && _db.LiveProductSkus.Any(s => s.Id == x.ProductSkuId), ct);
        if (row == null) return NotFound();
        return await ImmediateAsync(() => _crud.SaveVendorAsync(row.ProductSkuId, row.VendorId, row.VendorProductCode, row.Remark, !row.IsActive, Actor, ct, row.Id));
    }

    private async Task ValidateSkuVendor(ProductSkuVendorEditViewModel m,long? id,CancellationToken ct)
    {
        if(!await _db.LiveProductSkus.AnyAsync(x=>x.Id==m.ProductSkuId,ct))ModelState.AddModelError(nameof(m.ProductSkuId),"SKU 不存在。");
        if(!await _db.Vendors.AnyAsync(x=>x.Id==m.VendorId&&x.IsActive,ct))ModelState.AddModelError(nameof(m.VendorId),"請選擇有效的供應商。");
        if(await _db.ProductSkuVendors.AnyAsync(x=>x.ProductSkuId==m.ProductSkuId&&x.VendorId==m.VendorId&&x.Id!=id,ct))ModelState.AddModelError(nameof(m.VendorId),"此 SKU 已設定該供應商。");
        if(!await _db.Units.AnyAsync(x=>x.Id==m.PurchaseUnitId&&x.IsActive,ct))ModelState.AddModelError(nameof(m.PurchaseUnitId),"請選擇有效的採購單位。");
        if(m.CurrencyId.HasValue&&!await _db.Currencies.AnyAsync(x=>x.Id==m.CurrencyId&&x.IsActive,ct))ModelState.AddModelError(nameof(m.CurrencyId),"請選擇有效的幣別。");
        if(m.DefaultPurchasePrice.HasValue&&!m.CurrencyId.HasValue)ModelState.AddModelError(nameof(m.CurrencyId),"輸入預設採購價時必須選擇幣別。");
        if(m.IsPreferred&&!m.IsActive)ModelState.AddModelError(nameof(m.IsPreferred),"停用的供應商不可設為優先供應商。");
    }
    private async Task SkuVendorOptions(ProductSkuVendorEditViewModel m,CancellationToken ct)
    {
        m.Units=await _db.Units.AsNoTracking().Where(x=>x.IsActive||x.Id==m.PurchaseUnitId).OrderBy(x=>x.UnitName).Select(x=>new SelectListItem(x.UnitName,x.Id.ToString())).ToListAsync(ct);
        m.Currencies=await _db.Currencies.AsNoTracking().Where(x=>x.IsActive||x.Id==m.CurrencyId).OrderBy(x=>x.SortOrder).Select(x=>new SelectListItem($"{x.CurrencyCode}｜{x.CurrencyName}",x.Id.ToString())).ToListAsync(ct);
        if(m.VendorId>0)m.VendorDisplayName=await _db.Vendors.AsNoTracking().Where(x=>x.Id==m.VendorId).Select(x=>x.VendorName).FirstOrDefaultAsync(ct)??string.Empty;
    }
    private static void FillSkuVendorHeader(ProductSkuVendorEditViewModel m,ProductSku sku){m.ProductId=sku.ProductId;m.ProductCode=sku.Product.ProductCode;m.ProductName=sku.Product.ProductName;m.SkuCode=sku.SkuCode;m.SkuName=sku.SkuName??string.Empty;}

    [HttpGet, Authorize(Policy="Product.Products.View")]
    public async Task<IActionResult> Lookup(string type, string? keyword, CancellationToken ct)
    {
        var k=(keyword??string.Empty).Trim();
        object rows=type switch
        {
            "ProductType" => await _db.ProductTypes.AsNoTracking().Where(x=>x.IsActive&&(k==""||x.TypeCode.Contains(k)||x.TypeName.Contains(k))).OrderBy(x=>x.SortOrder).Take(100).Select(x=>new{x.Id,Code=x.TypeCode,Name=x.TypeName}).ToListAsync(ct),
            "ProductCategory" => await _db.ProductCategories.AsNoTracking().Where(x=>x.IsActive&&(k==""||x.CategoryCode.Contains(k)||x.CategoryName.Contains(k))).OrderBy(x=>x.SortOrder).Take(100).Select(x=>new{x.Id,Code=x.CategoryCode,Name=x.CategoryName}).ToListAsync(ct),
            "ProductBrand" => await _db.ProductBrands.AsNoTracking().Where(x=>x.IsActive&&(k==""||x.BrandCode.Contains(k)||x.BrandName.Contains(k))).OrderBy(x=>x.SortOrder).Take(100).Select(x=>new{x.Id,Code=x.BrandCode,Name=x.BrandName}).ToListAsync(ct),
            "Vendor" => await _db.Vendors.AsNoTracking().Where(x=>x.IsActive&&(k==""||(x.VendorCode!=null&&x.VendorCode.Contains(k))||x.VendorName.Contains(k)||(x.TaxIdNumber!=null&&x.TaxIdNumber.Contains(k)))).OrderBy(x=>x.VendorName).Take(100).Select(x=>new{x.Id,Code=x.VendorCode??string.Empty,Name=x.VendorName}).ToListAsync(ct),
            "Unit" => await _db.Units.AsNoTracking().Where(x=>x.IsActive&&(k==""||x.UnitCode.Contains(k)||x.UnitName.Contains(k))).OrderBy(x=>x.UnitName).Take(100).Select(x=>new{x.Id,Code=x.UnitCode,Name=x.UnitName}).ToListAsync(ct),
            _ => Array.Empty<object>()
        };
        return Json(rows);
    }

    private async Task SkuOptions(ProductSkuEditViewModel m,CancellationToken ct)
    {
        m.Units=await _db.Units.AsNoTracking().Where(x=>x.IsActive||x.Id==m.BaseUnitId||x.Id==m.PurchaseUnitId||x.Id==m.SalesUnitId).OrderBy(x=>x.UnitName).Select(x=>new SelectListItem(x.UnitName,x.Id.ToString())).ToListAsync(ct);
        if(m.BaseUnitId>0)m.BaseUnitDisplayName=await _db.Units.AsNoTracking().Where(x=>x.Id==m.BaseUnitId).Select(x=>x.UnitName).FirstOrDefaultAsync(ct)??string.Empty;
        if(m.PurchaseUnitId.HasValue)m.PurchaseUnitDisplayName=await _db.Units.AsNoTracking().Where(x=>x.Id==m.PurchaseUnitId).Select(x=>x.UnitName).FirstOrDefaultAsync(ct)??string.Empty;
        if(m.SalesUnitId.HasValue)m.SalesUnitDisplayName=await _db.Units.AsNoTracking().Where(x=>x.Id==m.SalesUnitId).Select(x=>x.UnitName).FirstOrDefaultAsync(ct)??string.Empty;
    }
    private async Task ValidateSku(ProductSkuEditViewModel m,int? id,CancellationToken ct)
    {
        var code=N(m.SkuCode);
        if(code==null)ModelState.AddModelError(nameof(m.SkuCode),"請輸入 SKU 代碼。");
        else if(await _db.ProductSkus.AnyAsync(x=>x.SkuCode==code&&x.Id!=id,ct))ModelState.AddModelError(nameof(m.SkuCode),"SKU 代碼已存在。");
        var product=await _db.LiveProducts.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==m.ProductId,ct);
        if(product!=null)
        {
            try
            {
                m.SkuName=await new ProductSkuNamingService(_db).ResolveAsync(product,id,m.SkuName,m.RegenerateSkuName,ct);
                ModelState.Remove(nameof(m.SkuName));
            }
            catch(InvalidOperationException ex){ModelState.AddModelError(nameof(m.SkuName),ex.Message);}
        }
        var barcode=N(m.Barcode);if(barcode!=null&&await _db.ProductSkus.AnyAsync(x=>x.Barcode==barcode&&x.Id!=id,ct))ModelState.AddModelError(nameof(m.Barcode),"條碼已被其他 SKU 使用。");
        if(!await _db.LiveProducts.AnyAsync(x=>x.Id==m.ProductId,ct))ModelState.AddModelError(nameof(m.ProductId),"品項不存在。");
        if(!await _db.Units.AnyAsync(x=>x.Id==m.BaseUnitId&&x.IsActive,ct))ModelState.AddModelError(nameof(m.BaseUnitId),"請選擇有效的基本單位。");
        if(m.PurchaseUnitId.HasValue&&!await _db.Units.AnyAsync(x=>x.Id==m.PurchaseUnitId&&x.IsActive,ct))ModelState.AddModelError(nameof(m.PurchaseUnitId),"請選擇有效的採購單位。");
        if(m.SalesUnitId.HasValue&&!await _db.Units.AnyAsync(x=>x.Id==m.SalesUnitId&&x.IsActive,ct))ModelState.AddModelError(nameof(m.SalesUnitId),"請選擇有效的銷售單位。");
        if(m.IsDefault&&!m.IsActive)ModelState.AddModelError(nameof(m.IsDefault),"停用的 SKU 不可設為預設 SKU。");
    }

    private async Task Options(ProductEditViewModel m,CancellationToken ct)
    {
        if(m.ProductCategoryId>0)m.ProductCategoryDisplayName=await _db.ProductCategories.AsNoTracking().Where(x=>x.Id==m.ProductCategoryId).Select(x=>x.CategoryName).FirstOrDefaultAsync(ct)??string.Empty;
        if(m.ProductBrandId.HasValue)m.ProductBrandDisplayName=await _db.ProductBrands.AsNoTracking().Where(x=>x.Id==m.ProductBrandId).Select(x=>x.BrandName).FirstOrDefaultAsync(ct)??string.Empty;
        if(m.BaseUnitId>0)m.BaseUnitDisplayName=await _db.Units.AsNoTracking().Where(x=>x.Id==m.BaseUnitId).Select(x=>x.UnitName).FirstOrDefaultAsync(ct)??string.Empty;
    }
    private async Task Validate(ProductEditViewModel m, string code, CancellationToken ct)
    {
        if (await _db.Products.AnyAsync(x => x.ProductCode == code, ct))
            ModelState.AddModelError(nameof(m.ProductCategoryId), "物料代碼已存在，請重新儲存。");
        try { await new ProductSkuNamingService(_db).ValidateProductAsync(new GTec.Domain.Entities.Product{ProductName=N(m.ProductName)??"",ProductBrandId=m.ProductBrandId},ct); }
        catch(InvalidOperationException ex){ModelState.AddModelError(nameof(m.ProductName),ex.Message);}

        var type=await _db.ProductTypes.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==m.ProductTypeId,ct);
        if(type==null||!type.IsActive)ModelState.AddModelError(nameof(m.ProductTypeId),"請選擇有效的品項類型。");

        var cat=await _db.ProductCategories.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==m.ProductCategoryId,ct);
        if(cat==null||!cat.IsActive)ModelState.AddModelError(nameof(m.ProductCategoryId),"請選擇有效的品項分類。");
        else if(cat.ProductTypeId!=m.ProductTypeId)ModelState.AddModelError(nameof(m.ProductCategoryId),"品項分類不屬於選定的品項類型。");

        if(m.ProductBrandId.HasValue)
        {
            var brand=await _db.ProductBrands.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==m.ProductBrandId,ct);
            if(brand==null||!brand.IsActive)ModelState.AddModelError(nameof(m.ProductBrandId),"請選擇有效的品牌。");
        }
        var unit=await _db.Units.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==m.BaseUnitId,ct);
        if(unit==null||!unit.IsActive)ModelState.AddModelError(nameof(m.BaseUnitId),"請選擇有效的基本單位。");

        if(type!=null)
        {
            if(m.IsStockItem&&!type.AllowsStock)ModelState.AddModelError(nameof(m.IsStockItem),"選定的品項類型不允許庫存管理。");
            if(m.IsAssetItem&&!type.AllowsAssetConversion)ModelState.AddModelError(nameof(m.IsAssetItem),"選定的品項類型不允許轉入資產。");
            if(m.IsSerialManaged&&!type.AllowsSerialTracking)ModelState.AddModelError(nameof(m.IsSerialManaged),"選定的品項類型不允許序號管理。");
            if(m.IsBatchManaged&&!type.AllowsBatchTracking)ModelState.AddModelError(nameof(m.IsBatchManaged),"選定的品項類型不允許批號管理。");
        }
        if(m.SafetyStockLevel.HasValue&&!m.IsStockItem)ModelState.AddModelError(nameof(m.SafetyStockLevel),"設定安全庫存前必須啟用庫存品。");
        if(m.IsPublished&&!m.IsSellable)ModelState.AddModelError(nameof(m.IsPublished),"品項上架前必須先允許銷售。");
        var slug=N(m.Slug);
        if(m.IsPublished&&slug==null)ModelState.AddModelError(nameof(m.Slug),"B2B 上架時必須輸入網址代稱。");
        if(slug!=null&&await _db.ProductCommerceProfiles.AsNoTracking().AnyAsync(x=>x.Slug==slug,ct))
            ModelState.AddModelError(nameof(m.Slug),"網址代稱已被其他品項使用。");
    }
    private static ProductEditViewModel Map(GTec.Domain.Entities.Product p)=>new(){Id=p.Id,ProductCode=p.ProductCode,ProductName=p.ProductName,ProductTypeId=p.ProductTypeId,ProductCategoryId=p.ProductCategoryId,ProductBrandId=p.ProductBrandId,BaseUnitId=p.BaseUnitId,ModelNumber=p.ModelNumber,ManufacturerPartNumber=p.ManufacturerPartNumber,ShortDescription=p.ShortDescription,Description=p.Description,SpecificationSummary=p.SpecificationSummary,IsActive=p.IsActive,IsPurchasable=p.InternalProfile?.IsPurchasable??true,IsStockItem=p.InternalProfile?.IsStockItem??true,IsAssetItem=p.InternalProfile?.IsAssetItem??false,IsSerialManaged=p.InternalProfile?.IsSerialManaged??false,IsBatchManaged=p.InternalProfile?.IsBatchManaged??false,SafetyStockLevel=p.InternalProfile?.SafetyStockLevel,StandardCost=p.InternalProfile?.StandardCost,IsSellable=p.CommerceProfile?.IsSellable??false,IsPublished=p.CommerceProfile?.IsPublished??false,Slug=p.CommerceProfile?.Slug,ReferencePrice=p.CommerceProfile?.ReferencePrice,DisplayOrder=p.CommerceProfile?.DisplayOrder??0};
    private static string? N(string? v)=>string.IsNullOrWhiteSpace(v)?null:v.Trim();
}
