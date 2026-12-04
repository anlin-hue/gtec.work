using System.Data;
using System.Security.Claims;
using GTec.Application.Storage.Interfaces;
using GTec.Infrastructure.Services.Common;
using GTec.Procurix.Web.Inventory.Lookup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace GTec.Procurix.Web.Areas.Product.Controllers;

public sealed partial class ProductsController
{
    [HttpPost("/Pwa/PhotoManagement/Product/{id:int}/Upload"), ValidateAntiForgeryToken, SkipStatusCodePages]
    [Authorize(Policy = "Product.Products.View"), Authorize(Policy = "Product.Products.Edit")]
    [RequestSizeLimit(22 * 1024 * 1024)]
    public async Task<IActionResult> CaptureProductUpload(int id, IFormFile? file, Guid uploadId, string? caption,
        [FromServices] ICloudStorageService storage, [FromServices] ILogger<ProductsController> logger, CancellationToken ct)
    {
        if (!ModelState.IsValid || uploadId == Guid.Empty || file == null || caption?.Length > 200)
            return BadRequest(new { message = "照片或備註不符合規定。" });
        return await UploadProductMediaAsync(id, [file], caption?.Trim(), storage, logger, ct, uploadId);
    }

    [HttpPost("/Pwa/PhotoManagement/Product/{id:int}/Change"), ValidateAntiForgeryToken, SkipStatusCodePages]
    [Authorize(Policy = "Product.Products.View"), Authorize(Policy = "Product.Products.Edit")]
    public async Task<IActionResult> CaptureProductChange(int id, string action, long photoId, long[]? order,
        string? version, string? caption, CancellationToken ct)
    {
        if (!ModelState.IsValid || version?.Length != 64 || caption?.Length > PhotoGalleryView.ProductCaptionLimit ||
            action is not ("primary" or "sort" or "caption" or "delete"))
            return BadRequest(new { message = "照片操作資料不符。" });

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(_db, $"ProductMedia.{id}", ct);
        if (!await _db.LiveProducts.AnyAsync(p => p.Id == id, ct)) return NotFound();
        var photos = await ActiveProductImages(id).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync(ct);
        var before = photos.Select(p => new CapturePhotoVersionRow(p.Id, p.SortOrder, p.IsPrimary, p.Description ?? p.Title, p.UpdatedAt)).ToArray();
        if (!string.Equals(version, CapturePhotoVersionRow.Calculate(before), StringComparison.Ordinal))
            return Conflict(new { message = "照片清單已變更，請重新整理後再試。" });

        if (action == "sort")
        {
            if (order == null || !order.Order().SequenceEqual(photos.Select(p => p.Id).Order()))
                return BadRequest(new { message = "照片排序不完整。" });
            var positions = photos.Select(p => p.SortOrder).ToArray();
            for (var i = 0; i < order.Length; i++)
                photos.Single(p => p.Id == order[i]).SortOrder = positions[i];
        }
        else
        {
            var photo = photos.SingleOrDefault(p => p.Id == photoId);
            if (photo == null) return NotFound();
            if (action == "caption")
                photo.Description = caption?.Trim() ?? "";
            else if (action == "primary")
            {
                await _db.ProductMedia.Where(p => p.ProductId == id && p.IsPrimary && p.Id != photoId)
                    .ExecuteUpdateAsync(u => u.SetProperty(p => p.IsPrimary, false), ct);
                foreach (var other in photos.Where(p => p.Id != photoId)) other.IsPrimary = false;
                photo.IsPrimary = true;
            }
            else
            {
                var wasPrimary = photo.IsPrimary;
                photo.IsActive = photo.IsPrimary = false;
                if (wasPrimary && photos.FirstOrDefault(p => p.IsActive) is { } replacement)
                {
                    await _db.SaveChangesAsync(ct);
                    replacement.IsPrimary = true;
                }
            }
        }

        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        foreach (var photo in photos)
        {
            photo.UpdatedAt = DateTime.UtcNow;
            photo.UpdatedById = actor;
        }
        await _crud.AuditAsync("CapturePhoto" + action, "Product", id, actor, before,
            photos.Select(p => new { p.Id, p.SortOrder, p.IsPrimary, p.IsActive, p.Title, p.Description }).ToArray(), null, ct);
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new { saved = true });
    }

    private static async Task<bool> IsCaptureImageAsync(IFormFile file, CancellationToken ct)
    {
        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var read = await input.ReadAtLeastAsync(header, header.Length, false, ct);
        return (Path.GetExtension(file.FileName).ToLowerInvariant(), file.ContentType) switch
        {
            (".jpg" or ".jpeg", "image/jpeg") => read >= 3 && header[0] == 255 && header[1] == 216 && header[2] == 255,
            (".png", "image/png") => read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            (".gif", "image/gif") => read >= 6 && (header.AsSpan(0, 6).SequenceEqual("GIF87a"u8) || header.AsSpan(0, 6).SequenceEqual("GIF89a"u8)),
            (".webp", "image/webp") => read >= 12 && header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
    }
}
