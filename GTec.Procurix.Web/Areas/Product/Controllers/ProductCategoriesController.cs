using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Product.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Product.Controllers;

[Area("Product")]
[Authorize]
[Route("Product/[controller]/[action]")]
public sealed class ProductCategoriesController : Controller
{
    private readonly ApplicationDbContext _db;
    public ProductCategoriesController(ApplicationDbContext db) => _db = db;

    [HttpGet, Authorize(Policy = "Product.Categories.Manage")]
    public async Task<IActionResult> Index(string? keyword, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        keyword = keyword?.Trim();
        pageSize = new[] { 10, 20, 50, 100 }.Contains(pageSize) ? pageSize : 20;
        var query = _db.ProductCategories.AsNoTracking().Include(x => x.ProductType).Include(x => x.ParentCategory).AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(x => x.CategoryCode.Contains(keyword) || x.CategoryName.Contains(keyword));
        var totalCount = await query.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);
        var rows = await query.OrderBy(x => x.ProductType.SortOrder).ThenBy(x => x.SortOrder).ThenBy(x => x.CategoryName)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        ViewBag.Keyword = keyword ?? string.Empty;
        ViewBag.Page = page; ViewBag.PageSize = pageSize; ViewBag.TotalCount = totalCount; ViewBag.TotalPages = totalPages;
        return View(rows);
    }

    [HttpGet, Authorize(Policy = "Product.Categories.Manage")]
    public async Task<IActionResult> Create(CancellationToken ct) { var m = new ProductCategoryEditViewModel { IsActive = true }; await LoadOptions(m, ct); return View(m); }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = "Product.Categories.Manage")]
    public async Task<IActionResult> Create(ProductCategoryEditViewModel m, CancellationToken ct)
    {
        await Validate(m, null, ct);
        if (!ModelState.IsValid) { await LoadOptions(m, ct); return View(m); }
        _db.ProductCategories.Add(new ProductCategory { CategoryCode = m.CategoryCode.Trim().ToUpperInvariant(), CategoryName = m.CategoryName.Trim(), ProductTypeId = m.ProductTypeId, ParentCategoryId = m.ParentCategoryId, Description = Normalize(m.Description), SortOrder = m.SortOrder, IsActive = m.IsActive, CreatedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync(ct);
        TempData["ProductSuccess"] = "品項分類新增成功。";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:int}"), Authorize(Policy = "Product.Categories.Manage")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var x = await _db.ProductCategories.AsNoTracking().FirstOrDefaultAsync(z => z.Id == id, ct);
        if (x == null) return NotFound();
        var m = new ProductCategoryEditViewModel { Id = x.Id, CategoryCode = x.CategoryCode, CategoryName = x.CategoryName, ProductTypeId = x.ProductTypeId, ParentCategoryId = x.ParentCategoryId, Description = x.Description, SortOrder = x.SortOrder, IsActive = x.IsActive };
        await LoadOptions(m, ct); return View(m);
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, Authorize(Policy = "Product.Categories.Manage")]
    public async Task<IActionResult> Edit(int id, ProductCategoryEditViewModel m, CancellationToken ct)
    {
        if (m.Id != id) return BadRequest();
        await Validate(m, id, ct);
        if (!ModelState.IsValid) { await LoadOptions(m, ct); return View(m); }
        var x = await _db.ProductCategories.FirstOrDefaultAsync(z => z.Id == id, ct);
        if (x == null) return NotFound();
        x.CategoryCode = m.CategoryCode.Trim().ToUpperInvariant(); x.CategoryName = m.CategoryName.Trim(); x.ProductTypeId = m.ProductTypeId; x.ParentCategoryId = m.ParentCategoryId; x.Description = Normalize(m.Description); x.SortOrder = m.SortOrder; x.IsActive = m.IsActive; x.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["ProductSuccess"] = "品項分類更新成功。";
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadOptions(ProductCategoryEditViewModel m, CancellationToken ct)
    {
        m.ProductTypes = await _db.ProductTypes.AsNoTracking().Where(x => x.IsActive || x.Id == m.ProductTypeId).OrderBy(x => x.SortOrder).Select(x => new SelectListItem(x.TypeName, x.Id.ToString())).ToListAsync(ct);
        m.ParentCategories = await _db.ProductCategories.AsNoTracking().Where(x => (x.IsActive || x.Id == m.ParentCategoryId) && x.Id != m.Id).OrderBy(x => x.SortOrder).Select(x => new SelectListItem(x.CategoryName, x.Id.ToString())).ToListAsync(ct);
    }

    [HttpPost("{id:int}"), ValidateAntiForgeryToken, Authorize(Policy = "Product.Categories.Manage")]
    public async Task<IActionResult> ToggleActive(int id, CancellationToken ct)
    {
        var item = await _db.ProductCategories.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item == null) return NotFound();
        item.IsActive = !item.IsActive;
        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["ProductSuccess"] = item.IsActive ? "品項分類已啟用。" : "品項分類已停用。";
        return RedirectToAction(nameof(Index));
    }

    private async Task Validate(ProductCategoryEditViewModel m, int? id, CancellationToken ct)
    {
        var code = Normalize(m.CategoryCode)?.ToUpperInvariant();
        if (code == null) ModelState.AddModelError(nameof(m.CategoryCode), "請輸入分類代碼。");
        else if (await _db.ProductCategories.AnyAsync(x => x.CategoryCode == code && x.Id != id, ct)) ModelState.AddModelError(nameof(m.CategoryCode), "分類代碼已存在。");
        if (Normalize(m.CategoryName) == null) ModelState.AddModelError(nameof(m.CategoryName), "請輸入分類名稱。");
        var existingTypeId = id.HasValue
            ? await _db.ProductCategories.AsNoTracking().Where(x => x.Id == id.Value).Select(x => (int?)x.ProductTypeId).FirstOrDefaultAsync(ct)
            : null;
        if (!await _db.ProductTypes.AsNoTracking().AnyAsync(x => x.Id == m.ProductTypeId && (x.IsActive || x.Id == existingTypeId), ct))
            ModelState.AddModelError(nameof(m.ProductTypeId), "請選擇有效的品項類型。");
        if (m.ParentCategoryId == id) ModelState.AddModelError(nameof(m.ParentCategoryId), "不可選擇自己作為上層分類。");
        if (m.ParentCategoryId.HasValue)
        {
            var parent = await _db.ProductCategories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == m.ParentCategoryId, ct);
            var isExistingParent = id.HasValue && await _db.ProductCategories.AsNoTracking()
                .AnyAsync(x => x.Id == id.Value && x.ParentCategoryId == m.ParentCategoryId, ct);
            if (parent == null || (!parent.IsActive && !isExistingParent)) ModelState.AddModelError(nameof(m.ParentCategoryId), "請選擇有效的上層分類。");
            else if (parent.ProductTypeId != m.ProductTypeId) ModelState.AddModelError(nameof(m.ParentCategoryId), "上層分類必須屬於相同品項類型。");
            else if (id.HasValue && await IsDescendantAsync(parent.Id, id.Value, ct)) ModelState.AddModelError(nameof(m.ParentCategoryId), "不可選擇目前分類的下層分類作為上層分類。");
        }
    }
    private async Task<bool> IsDescendantAsync(int candidateParentId, int currentId, CancellationToken ct)
    {
        var nextId = candidateParentId;
        var visited = new HashSet<int>();
        while (visited.Add(nextId))
        {
            if (nextId == currentId) return true;
            var parentId = await _db.ProductCategories.AsNoTracking()
                .Where(x => x.Id == nextId)
                .Select(x => x.ParentCategoryId)
                .FirstOrDefaultAsync(ct);
            if (!parentId.HasValue) return false;
            nextId = parentId.Value;
        }
        return true;
    }
    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
