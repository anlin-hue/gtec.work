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
public sealed class ProductBrandsController : Controller
{
    private readonly ApplicationDbContext _db;
    public ProductBrandsController(ApplicationDbContext db) => _db = db;

    [HttpGet, Authorize(Policy = "Product.Brands.Manage")]
    public async Task<IActionResult> Index(string? keyword, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        keyword = keyword?.Trim();
        pageSize = new[] { 10, 20, 50, 100 }.Contains(pageSize) ? pageSize : 20;
        var query = _db.ProductBrands.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(x => x.BrandCode.Contains(keyword) || x.BrandName.Contains(keyword));
        var totalCount = await query.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);
        var rows = await query.OrderBy(x => x.SortOrder).ThenBy(x => x.BrandName)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        ViewBag.Keyword = keyword ?? string.Empty;
        ViewBag.Page = page; ViewBag.PageSize = pageSize; ViewBag.TotalCount = totalCount; ViewBag.TotalPages = totalPages;
        return View(rows);
    }

    [HttpGet, Authorize(Policy = "Product.Brands.Manage")]
    public IActionResult Create() => View(new ProductBrandEditViewModel { IsActive = true });

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "Product.Brands.Manage")]
    public async Task<IActionResult> Create(ProductBrandEditViewModel m, CancellationToken ct)
    {
        await Validate(m, null, ct);
        if (!ModelState.IsValid) return View(m);
        _db.ProductBrands.Add(new ProductBrand { BrandCode = m.BrandCode.Trim().ToUpperInvariant(), BrandName = m.BrandName.Trim(), Description = Normalize(m.Description), Website = Normalize(m.Website), SortOrder = m.SortOrder, IsActive = m.IsActive, CreatedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync(ct);
        TempData["ProductSuccess"] = "品牌新增成功。";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:int}"), Authorize(Policy = "Product.Brands.Manage")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var x = await _db.ProductBrands.AsNoTracking().FirstOrDefaultAsync(z => z.Id == id, ct);
        return x == null ? NotFound() : View(new ProductBrandEditViewModel { Id = x.Id, BrandCode = x.BrandCode, BrandName = x.BrandName, Description = x.Description, Website = x.Website, SortOrder = x.SortOrder, IsActive = x.IsActive });
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, Authorize(Policy = "Product.Brands.Manage")]
    public async Task<IActionResult> Edit(int id, ProductBrandEditViewModel m, CancellationToken ct)
    {
        if (m.Id != id) return BadRequest();
        await Validate(m, id, ct);
        if (!ModelState.IsValid) return View(m);
        var x = await _db.ProductBrands.FirstOrDefaultAsync(z => z.Id == id, ct);
        if (x == null) return NotFound();
        x.BrandCode = m.BrandCode.Trim().ToUpperInvariant(); x.BrandName = m.BrandName.Trim(); x.Description = Normalize(m.Description); x.Website = Normalize(m.Website); x.SortOrder = m.SortOrder; x.IsActive = m.IsActive; x.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["ProductSuccess"] = "品牌更新成功。";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, Authorize(Policy = "Product.Brands.Manage")]
    public async Task<IActionResult> ToggleActive(int id, CancellationToken ct)
    {
        var item = await _db.ProductBrands.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item == null) return NotFound();
        item.IsActive = !item.IsActive;
        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["ProductSuccess"] = item.IsActive ? "品牌已啟用。" : "品牌已停用。";
        return RedirectToAction(nameof(Index));
    }

    private async Task Validate(ProductBrandEditViewModel m, int? id, CancellationToken ct)
    {
        var code = Normalize(m.BrandCode)?.ToUpperInvariant();
        if (code == null) ModelState.AddModelError(nameof(m.BrandCode), "請輸入品牌代碼。");
        else if (await _db.ProductBrands.AnyAsync(x => x.BrandCode == code && x.Id != id, ct)) ModelState.AddModelError(nameof(m.BrandCode), "品牌代碼已存在。");
        if (Normalize(m.BrandName) == null) ModelState.AddModelError(nameof(m.BrandName), "請輸入品牌名稱。");
    }
    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
