using GTec.Application.Storage.Interfaces;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "Admin.SystemSettings.View")]
[Route("Admin/[controller]/[action]")]
public sealed class TemporaryStorageController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ICloudStorageService _storage;

    public TemporaryStorageController(ApplicationDbContext db, ICloudStorageService storage)
    {
        _db = db;
        _storage = storage;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? keyword,
        string? lifecycle,
        string? moduleCode,
        bool? isExpired,
        DateTime? createdFrom,
        DateTime? createdTo,
        int pageIndex = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        pageIndex = Math.Max(1, pageIndex);
        pageSize = new[] { 10, 20, 50, 100 }.Contains(pageSize) ? pageSize : 20;

        var baseQuery = _db.FileMasters.AsNoTracking()
            .Where(x => x.IsActive && x.DeletedAt == null && (x.StorageLifecycle == "TEMP" || x.StorageLifecycle == "WORKSPACE"));

        var totalFiles = await baseQuery.CountAsync(cancellationToken);
        var totalBytes = await baseQuery.SumAsync(x => (long?)x.FileSizeBytes, cancellationToken) ?? 0L;
        var expiredQuery = baseQuery.Where(x => x.ExpiresAt != null && x.ExpiresAt <= now);
        var expiredFiles = await expiredQuery.CountAsync(cancellationToken);
        var expiredBytes = await expiredQuery.SumAsync(x => (long?)x.FileSizeBytes, cancellationToken) ?? 0L;
        var moduleOptions = await baseQuery.Select(x => x.ModuleCode).Where(x => x != null && x != "").Distinct().OrderBy(x => x).ToListAsync(cancellationToken);

        var query = baseQuery;
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            query = query.Where(x =>
                x.OriginalFileName.Contains(k) ||
                x.ReferenceId.Contains(k) ||
                x.ReferenceType.Contains(k));
        }
        if (!string.IsNullOrWhiteSpace(lifecycle))
        {
            query = query.Where(x => x.StorageLifecycle == lifecycle);
        }
        if (!string.IsNullOrWhiteSpace(moduleCode))
        {
            query = query.Where(x => x.ModuleCode == moduleCode);
        }
        if (isExpired == true)
        {
            query = query.Where(x => x.ExpiresAt != null && x.ExpiresAt <= now);
        }
        else if (isExpired == false)
        {
            query = query.Where(x => x.ExpiresAt == null || x.ExpiresAt > now);
        }
        if (createdFrom.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(createdFrom.Value.Date, DateTimeKind.Local).ToUniversalTime();
            query = query.Where(x => x.CreatedAt >= fromUtc);
        }
        if (createdTo.HasValue)
        {
            var toUtc = DateTime.SpecifyKind(createdTo.Value.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime();
            query = query.Where(x => x.CreatedAt < toUtc);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        pageIndex = Math.Min(pageIndex, totalPages);

        var rows = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new TemporaryStorageItemViewModel
            {
                Id = x.Id,
                FileName = x.OriginalFileName,
                ModuleCode = x.ModuleCode,
                ReferenceType = x.ReferenceType,
                ReferenceId = x.ReferenceId,
                Lifecycle = x.StorageLifecycle,
                SizeBytes = x.FileSizeBytes,
                CreatedAt = x.CreatedAt,
                ExpiresAt = x.ExpiresAt,
                ObjectName = x.ObjectName
            })
            .ToListAsync(cancellationToken);

        return View(new TemporaryStorageIndexViewModel
        {
            TotalBytes = totalBytes,
            ExpiredBytes = expiredBytes,
            TotalFiles = totalFiles,
            ExpiredFiles = expiredFiles,
            TotalCount = totalCount,
            PageIndex = pageIndex,
            PageSize = pageSize,
            Keyword = keyword,
            Lifecycle = lifecycle,
            ModuleCode = moduleCode,
            IsExpired = isExpired,
            CreatedFrom = createdFrom,
            CreatedTo = createdTo,
            ModuleOptions = moduleOptions,
            Items = rows
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "Admin.SystemSettings.Edit")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var f = await _db.FileMasters.FirstOrDefaultAsync(
            x => x.Id == id && x.IsActive && (x.StorageLifecycle == "TEMP" || x.StorageLifecycle == "WORKSPACE"),
            cancellationToken);

        if (f != null)
        {
            await _storage.DeleteAsync(f.BucketName, f.ObjectName, cancellationToken);
            f.IsActive = false;
            f.StorageLifecycle = "DELETED";
            f.DeletedAt = DateTime.UtcNow;
            f.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = $"已清除暫存檔：{f.OriginalFileName}";
        }
        return RedirectToAction(nameof(Index), new { key = "system_config_08" });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "Admin.SystemSettings.Edit")]
    public async Task<IActionResult> ClearExpired(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var files = await _db.FileMasters
            .Where(x => x.IsActive && x.DeletedAt == null &&
                        (x.StorageLifecycle == "TEMP" || x.StorageLifecycle == "WORKSPACE") &&
                        x.ExpiresAt != null && x.ExpiresAt <= now)
            .ToListAsync(cancellationToken);

        foreach (var f in files)
        {
            try { await _storage.DeleteAsync(f.BucketName, f.ObjectName, cancellationToken); } catch { }
            f.IsActive = false;
            f.StorageLifecycle = "DELETED";
            f.DeletedAt = now;
            f.UpdatedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = $"已清除 {files.Count} 個逾期暫存檔。";
        return RedirectToAction(nameof(Index), new { key = "system_config_08" });
    }
}
