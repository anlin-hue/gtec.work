using System.Buffers.Binary;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GTec.Procurix.Web.Areas.Product.Controllers;

public sealed partial class ProductsController
{
    private sealed record CreatePhoto(IFormFile File, string ContentType);
    private const long CreatePhotoSizeLimit = 10 * 1024 * 1024;

    [HttpGet, Authorize(Policy = "Product.Products.Create")]
    public Task<IActionResult> CreateMasterPicker(string kind, string? keyword, int pageIndex = 1, CancellationToken ct = default) =>
        ProductMasterPickerAsync(kind, keyword, pageIndex, ct);

    [HttpGet, ProductPermission("Product.Products.Edit")]
    public Task<IActionResult> EditMasterPicker(string kind, string? keyword, int pageIndex = 1, CancellationToken ct = default) =>
        ProductMasterPickerAsync(kind, keyword, pageIndex, ct);

    private async Task<IActionResult> ProductMasterPickerAsync(string kind, string? keyword, int pageIndex = 1, CancellationToken ct = default, int? excludeProductId = null)
    {
        const int pageSize = 30;
        if (pageIndex < 1 || pageIndex > int.MaxValue / pageSize || keyword?.Length > 200) return BadRequest();
        var term = keyword?.Trim() ?? "";
        var query = kind switch
        {
            "Product" => _db.LiveProducts.Where(x => x.IsActive && x.Id != excludeProductId && (x.ProductCode.Contains(term) || x.ProductName.Contains(term)))
                .Select(x => new { x.Id, Code = x.ProductCode, Text = x.ProductName }),
            "ProductCategory" => _db.ProductCategories.Where(x => x.IsActive && x.ProductType.IsActive &&
                (x.CategoryCode.Contains(term) || x.CategoryName.Contains(term)))
                .Select(x => new { x.Id, Code = x.CategoryCode, Text = x.CategoryName }),
            "ProductBrand" => _db.ProductBrands.Where(x => x.IsActive &&
                (x.BrandCode.Contains(term) || x.BrandName.Contains(term)))
                .Select(x => new { x.Id, Code = x.BrandCode, Text = x.BrandName }),
            "Unit" => _db.Units.Where(x => x.IsActive &&
                (x.UnitCode.Contains(term) || x.UnitName.Contains(term)))
                .Select(x => new { x.Id, Code = x.UnitCode, Text = x.UnitName }),
            _ => null
        };
        if (query is null) return BadRequest();
        var rows = await query.OrderBy(x => x.Code).ThenBy(x => x.Id)
            .Skip((pageIndex - 1) * pageSize).Take(pageSize + 1).ToListAsync(ct);
        return Json(new { items = rows.Take(pageSize), next = rows.Count > pageSize ? (int?)pageIndex + 1 : null });
    }

    private async Task<List<CreatePhoto>> ValidateCreatePhotosAsync(IReadOnlyList<IFormFile> files, int? primaryIndex, CancellationToken ct)
    {
        var photos = new List<CreatePhoto>();
        if (files.Count > ProductImageLimit || (primaryIndex.HasValue && (primaryIndex < 0 || primaryIndex >= files.Count)))
        {
            ModelState.AddModelError("Photos", "最多上傳五張照片，且主圖必須是待上傳照片。");
            return photos;
        }

        foreach (var file in files)
        {
            var contentType = Path.GetExtension(file.FileName).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => null
            };
            if (contentType is null || file.Length is <= 0 or > CreatePhotoSizeLimit ||
                !await HasImageStructureAsync(file, contentType, ct))
            {
                ModelState.AddModelError("Photos", "請選擇有效的 JPG、PNG 或 WebP 照片，每張最多 10 MB。");
                break;
            }
            photos.Add(new(file, contentType));
        }
        return photos;
    }

    private static async Task<bool> HasImageStructureAsync(IFormFile file, string contentType, CancellationToken ct)
    {
        if (file.Length < 20) return false;
        await using var stream = file.OpenReadStream();
        var header = new byte[20];
        await stream.ReadExactlyAsync(header, ct);
        switch (contentType)
        {
            case "image/jpeg":
                if (header[0] != 0xff || header[1] != 0xd8 || header[2] != 0xff) return false;
                stream.Seek(-2, SeekOrigin.End);
                await stream.ReadExactlyAsync(header.AsMemory(0, 2), ct);
                return header[0] == 0xff && header[1] == 0xd9;
            case "image/png":
                if (file.Length < 45 || !header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
                    BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(8)) != 13 || !header.AsSpan(12, 4).SequenceEqual("IHDR"u8))
                    return false;
                stream.Seek(-12, SeekOrigin.End);
                await stream.ReadExactlyAsync(header.AsMemory(0, 12), ct);
                return header.AsSpan(0, 12).SequenceEqual(new byte[] { 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130 });
            case "image/webp":
                if (!header.AsSpan(0, 4).SequenceEqual("RIFF"u8) || !header.AsSpan(8, 4).SequenceEqual("WEBP"u8) ||
                    BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4)) + 8L != file.Length) return false;
                var chunk = header.AsSpan(12, 4);
                var size = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(16));
                return size > 0 && size + 20L <= file.Length &&
                    (chunk.SequenceEqual("VP8 "u8) || chunk.SequenceEqual("VP8L"u8) || chunk.SequenceEqual("VP8X"u8));
            default:
                return false;
        }
    }

    private async Task SaveCreatePhotosAsync(int id, IReadOnlyList<CreatePhoto> photos, int primaryIndex,
        List<string> storedObjects, CancellationToken ct, bool sku = false)
    {
        for (var i = 0; i < photos.Count; i++)
        {
            var (file, contentType) = photos[i];
            await using var stream = file.OpenReadStream();
            var upload = await _fileStorage.UploadAsync(new FileUploadRequestDto
            {
                Content = stream, OriginalFileName = file.FileName, ContentType = contentType, FileSizeBytes = file.Length,
                Prefix = sku ? $"product/sku/{id}" : "products/media/", ModuleCode = "PRODUCT", ReferenceType = sku ? "ProductSkuPhoto" : "PRODUCT", ReferenceId = id.ToString(),
                FileCategory = "photos", AccessScope = "INTERNAL", IsDownloadable = true,
                SortOrder = i + 1, UserId = Actor, ReportCompensationFailure = true
            }, ct);
            storedObjects.Add(upload.ObjectName);
            if (sku)
            {
                _db.Set<ProductSkuPhoto>().Add(new ProductSkuPhoto
                {
                    ProductSkuId = id, FileMasterId = upload.FileMasterId, SortOrder = i + 1,
                    IsPrimary = i == primaryIndex, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = Actor
                });
                continue;
            }
            var title = Path.GetFileNameWithoutExtension(file.FileName);
            _db.ProductMedia.Add(new ProductMedia
            {
                ProductId = id, FileMasterId = upload.FileMasterId, MediaType = "IMAGE",
                Title = title.Length > 200 ? title[..200] : title, IsPrimary = i == primaryIndex,
                SortOrder = i + 1, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedById = Actor
            });
        }
    }

    private async Task CompensateCreatePhotosAsync(IDbContextTransaction? transaction, ICloudStorageService storage,
        IReadOnlyCollection<string> storedObjects, ILogger logger, bool? transactionRolledBack = null)
    {
        var rolledBack = transactionRolledBack == true;
        try
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                rolledBack = true;
            }
        }
        catch (Exception error) { logger.LogWarning(error, "Product create rollback could not be confirmed."); }
        if (transaction != null) await transaction.DisposeAsync();
        foreach (var objectName in storedObjects.Distinct())
        {
            try
            {
                // A commit response can be lost. Keep any object with a committed reference.
                if (!rolledBack && await _db.FileMasters.AsNoTracking()
                    .AnyAsync(x => x.ObjectName == objectName, CancellationToken.None)) continue;
                await storage.DeleteAsync(objectName, CancellationToken.None);
            }
            catch (Exception error)
            {
                logger.LogError(error, "Product create compensation could not remove unreferenced object {ObjectName}.", objectName);
            }
        }
    }
}
