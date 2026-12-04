using System.Data;
using GTec.Application.Inventory.Lookup;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Services.Common;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Products;

public sealed class ProductSkuPhotoService(ApplicationDbContext db, IFileStorageAppService storage, ProductSkuCrudService crud)
{
    public sealed record Upload(Stream Content, string Name, string ContentType, long Size);

    public async Task UploadAsync(int skuId, IReadOnlyList<Upload> files, string actor, CancellationToken ct)
    {
        if (files.Count is < 1 or > 5) throw new InvalidOperationException("每品項最多五張照片。");
        foreach (var file in files)
        {
            SkuPhotoRules.Validate(Path.GetExtension(file.Name), file.ContentType, file.Size, 0, false, false, null, null);
            if (!file.Content.CanSeek) throw new InvalidOperationException("無法驗證圖片內容。");
            var header = new byte[12]; var read = await file.Content.ReadAsync(header, ct); file.Content.Position = 0;
            var valid = file.ContentType switch
            {
                "image/jpeg" => read >= 3 && header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff,
                "image/png" => read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137,80,78,71,13,10,26,10 }),
                "image/webp" => read >= 12 && System.Text.Encoding.ASCII.GetString(header,0,4) == "RIFF" && System.Text.Encoding.ASCII.GetString(header,8,4) == "WEBP",
                _ => false
            };
            if (!valid) throw new InvalidOperationException("圖片內容與檔案格式不符。");
        }
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        var sku = await db.LiveProductSkus.Include(x => x.Product).SingleAsync(x => x.Id == skuId, ct);
        if (!sku.IsActive || !sku.Product.IsActive) throw new InvalidOperationException("請先啟用品項與產品，再新增照片。");
        var photos = await db.Set<ProductSkuPhoto>().Where(x => x.ProductSkuId == skuId && x.IsActive).ToListAsync(ct);
        if (photos.Count + files.Count > SkuPhotoRules.MaxActive) throw new InvalidOperationException("每品項最多五張有效照片。");
        var sort = photos.Select(x => x.SortOrder).DefaultIfEmpty(0).Max();
        var primary = photos.Any(x => x.IsPrimary);
        foreach (var file in files)
        {
            var result = await storage.UploadAsync(new FileUploadRequestDto { Content = file.Content, OriginalFileName = Path.GetFileName(file.Name),
                ContentType = file.ContentType, FileSizeBytes = file.Size, ModuleCode = "PRODUCT", ReferenceType = "ProductSkuPhoto",
                ReferenceId = skuId.ToString(), Prefix = $"product/sku/{skuId}", FileCategory = "photos", UserId = actor }, ct);
            db.Set<ProductSkuPhoto>().Add(new ProductSkuPhoto { ProductSkuId = skuId, FileMasterId = result.FileMasterId,
                SortOrder = ++sort, IsPrimary = !primary, CreatedAt = DateTime.UtcNow, CreatedBy = actor });
            primary = true;
            await crud.AuditAsync("PhotoUpload", "ProductSku", skuId, actor, null, new { result.FileMasterId, SortOrder = sort }, null, ct);
        }
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
    }

    public async Task ChangeAsync(int skuId, string action, long photoId, long[]? order, string actor, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await NumberingCommitLock.AcquireAsync(db, "ProductSkuCrud", ct);
        if (!await db.LiveProductSkus.AnyAsync(x => x.Id == skuId, ct))
            throw new InvalidOperationException("品項不存在或已刪除。");
        var photos = await db.Set<ProductSkuPhoto>().Where(x => x.ProductSkuId == skuId && x.IsActive).OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct);
        var old = photos.Select(x => new { x.Id, x.IsPrimary, x.IsActive, x.SortOrder }).ToArray();
        if (action == "Sort")
        {
            if (order == null || order.Length != photos.Count || !order.Order().SequenceEqual(photos.Select(x => x.Id).Order()))
                throw new InvalidOperationException("照片排序資料已變更，請重新載入。");
            for (var i = 0; i < order.Length; i++) photos.Single(x => x.Id == order[i]).SortOrder = i + 1;
        }
        else
        {
            var selected = photos.SingleOrDefault(x => x.Id == photoId) ?? throw new InvalidOperationException("照片不存在。");
            if (action == "Delete") { selected.IsActive = false; selected.IsPrimary = false; }
            else if (action != "Primary") throw new InvalidOperationException("不支援的照片操作。");
            var next = action == "Primary" ? selected : photos.FirstOrDefault(x => x.IsActive);
            if (action == "Primary" || !photos.Any(x => x.IsActive && x.IsPrimary))
            {
                foreach (var p in photos) p.IsPrimary = false;
                await db.SaveChangesAsync(ct);
                if (next != null) next.IsPrimary = true;
            }
        }
        foreach (var photo in photos) { photo.UpdatedAt = DateTime.UtcNow; photo.UpdatedBy = actor; }
        await crud.AuditAsync("Photo" + action, "ProductSku", skuId, actor, old,
            photos.Select(x => new { x.Id, x.IsPrimary, x.IsActive, x.SortOrder }), null, ct);
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
    }
}
