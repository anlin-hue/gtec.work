using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Product.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Product.Controllers;

[Area("Product")]
[Authorize]
[Route("Product/[controller]/[action]")]
public sealed class ProductTypesController : Controller
{
    private readonly ApplicationDbContext _db;
    public ProductTypesController(ApplicationDbContext db) => _db = db;

    [HttpGet]
    [Authorize(Policy = "Product.Types.Manage")]
    public async Task<IActionResult> Index(string? keyword, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        keyword = keyword?.Trim();
        pageSize = new[] { 10, 20, 50, 100 }.Contains(pageSize) ? pageSize : 20;
        var query = _db.ProductTypes.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(x => x.TypeCode.Contains(keyword) || x.TypeName.Contains(keyword));
        var totalCount = await query.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);
        var rows = await query.OrderBy(x => x.SortOrder).ThenBy(x => x.TypeCode)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        ViewBag.Keyword = keyword ?? string.Empty;
        ViewBag.Page = page; ViewBag.PageSize = pageSize; ViewBag.TotalCount = totalCount; ViewBag.TotalPages = totalPages;
        return View(rows);
    }

    [HttpGet, Authorize(Policy = "Product.Types.Manage")]
    public IActionResult Create() => View(new ProductTypeEditViewModel { IsActive = true });

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "Product.Types.Manage")]
    public async Task<IActionResult> Create(ProductTypeEditViewModel m, CancellationToken ct)
    {
        await Validate(m, null, ct);
        if (!ModelState.IsValid) return View(m);
        _db.ProductTypes.Add(new ProductType { TypeCode = m.TypeCode.Trim().ToUpperInvariant(), TypeName = m.TypeName.Trim(), Description = Normalize(m.Description), AllowsStock = m.AllowsStock, AllowsAssetConversion = m.AllowsAssetConversion, AllowsSerialTracking = m.AllowsSerialTracking, AllowsBatchTracking = m.AllowsBatchTracking, SortOrder = m.SortOrder, IsActive = m.IsActive, CreatedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync(ct);
        TempData["ProductSuccess"] = "品項類型新增成功。";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:int}"), Authorize(Policy = "Product.Types.Manage")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var x = await _db.ProductTypes.AsNoTracking().FirstOrDefaultAsync(z => z.Id == id, ct);
        return x == null ? NotFound() : View(new ProductTypeEditViewModel { Id = x.Id, TypeCode = x.TypeCode, TypeName = x.TypeName, Description = x.Description, AllowsStock = x.AllowsStock, AllowsAssetConversion = x.AllowsAssetConversion, AllowsSerialTracking = x.AllowsSerialTracking, AllowsBatchTracking = x.AllowsBatchTracking, SortOrder = x.SortOrder, IsActive = x.IsActive });
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, Authorize(Policy = "Product.Types.Manage")]
    public async Task<IActionResult> Edit(int id, ProductTypeEditViewModel m, CancellationToken ct)
    {
        if (m.Id != id) return BadRequest();
        await Validate(m, id, ct);
        if (!ModelState.IsValid) return View(m);
        var x = await _db.ProductTypes.FirstOrDefaultAsync(z => z.Id == id, ct);
        if (x == null) return NotFound();
        x.TypeName = m.TypeName.Trim(); x.Description = Normalize(m.Description); x.AllowsStock = m.AllowsStock; x.AllowsAssetConversion = m.AllowsAssetConversion; x.AllowsSerialTracking = m.AllowsSerialTracking; x.AllowsBatchTracking = m.AllowsBatchTracking; x.SortOrder = m.SortOrder; x.IsActive = m.IsActive; x.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["ProductSuccess"] = "品項類型更新成功。";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, Authorize(Policy = "Product.Types.Manage")]
    public async Task<IActionResult> ToggleActive(int id, CancellationToken ct)
    {
        var item = await _db.ProductTypes.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item == null) return NotFound();
        item.IsActive = !item.IsActive;
        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["ProductSuccess"] = item.IsActive ? "品項類型已啟用。" : "品項類型已停用。";
        return RedirectToAction(nameof(Index));
    }

    private async Task Validate(ProductTypeEditViewModel m, int? id, CancellationToken ct)
    {
        var code = Normalize(m.TypeCode)?.ToUpperInvariant();
        if (code == null) ModelState.AddModelError(nameof(m.TypeCode), "請輸入類型代碼。");
        else if (await _db.ProductTypes.AnyAsync(x => x.TypeCode == code && x.Id != id, ct)) ModelState.AddModelError(nameof(m.TypeCode), "類型代碼已存在。");
        if (Normalize(m.TypeName) == null) ModelState.AddModelError(nameof(m.TypeName), "請輸入類型名稱。");
        if (id.HasValue)
        {
            var old = await _db.ProductTypes.AsNoTracking().Where(x => x.Id == id).Select(x => x.TypeCode).FirstOrDefaultAsync(ct);
            if (code != null && old != null && !string.Equals(old, code, StringComparison.OrdinalIgnoreCase)) ModelState.AddModelError(nameof(m.TypeCode), "類型代碼建立後不可修改。");
        }
    }
    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
