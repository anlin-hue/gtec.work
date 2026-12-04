using GTec.Application.Common.Models;
using GTec.Application.Masters;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Pwa.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa")]
[Authorize]
[Route("Pwa/Vendors")]
public sealed class VendorsController : Controller
{
    private const int BatchSize = 12;
    private readonly ApplicationDbContext _db;
    private readonly IVendorService _vendorService;

    public VendorsController(ApplicationDbContext db, IVendorService vendorService)
    {
        _db = db;
        _vendorService = vendorService;
    }

    [Authorize(Policy = "Masters.Vendors.View")]
    [HttpGet("")]
    public async Task<IActionResult> Index(
        string? keyword,
        int? categoryCodeId,
        string? contactKeyword,
        bool? isActive,
        CancellationToken cancellationToken)
    {
        var filter = NormalizeFilter(keyword, categoryCodeId, contactKeyword, isActive);
        var vendors = await QueryAsync(filter, 1, cancellationToken);
        return View(new PwaVendorLookupPageViewModel
        {
            Filter = filter,
            CategoryOptions = await _vendorService.GetVendorCategoryOptionsAsync(cancellationToken),
            Vendors = vendors
        });
    }

    [Authorize(Policy = "Masters.Vendors.View")]
    [HttpGet("Items")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Items(
        string? keyword,
        int? categoryCodeId,
        string? contactKeyword,
        bool? isActive,
        int pageIndex = 1,
        CancellationToken cancellationToken = default)
    {
        var filter = NormalizeFilter(keyword, categoryCodeId, contactKeyword, isActive);
        var result = await QueryAsync(filter, Math.Max(1, pageIndex), cancellationToken);
        Response.Headers["X-PWA-Has-More"] = (result.PageIndex * result.PageSize < result.TotalCount).ToString().ToLowerInvariant();
        Response.Headers["X-PWA-Total-Count"] = result.TotalCount.ToString();
        return PartialView("_VendorItems", result.Items.ToList());
    }

    private static PwaVendorLookupFilterViewModel NormalizeFilter(string? keyword, int? categoryCodeId, string? contactKeyword, bool? isActive)
        => new()
        {
            Keyword = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim(),
            CategoryCodeId = categoryCodeId is > 0 ? categoryCodeId : null,
            ContactKeyword = string.IsNullOrWhiteSpace(contactKeyword) ? null : contactKeyword.Trim(),
            IsActive = isActive
        };

    private async Task<PagedResult<PwaVendorLookupItemViewModel>> QueryAsync(
        PwaVendorLookupFilterViewModel filter,
        int pageIndex,
        CancellationToken cancellationToken)
    {
        var query = _db.Vendors.AsNoTracking().AsQueryable();

        if (filter.IsActive.HasValue)
            query = query.Where(x => x.IsActive == filter.IsActive.Value);
        else
            query = query.Where(x => x.IsActive);

        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var term = filter.Keyword;
            query = query.Where(x =>
                (x.VendorCode != null && x.VendorCode.Contains(term)) ||
                x.VendorName.Contains(term) ||
                (x.ShortName != null && x.ShortName.Contains(term)) ||
                (x.TaxIdNumber != null && x.TaxIdNumber.Contains(term)) ||
                (x.Phone != null && x.Phone.Contains(term)) ||
                (x.Email != null && x.Email.Contains(term)) ||
                (x.Address != null && x.Address.Contains(term)));
        }

        if (filter.CategoryCodeId.HasValue)
        {
            var categoryId = filter.CategoryCodeId.Value;
            query = query.Where(x => x.Categories.Any(c => c.IsActive && c.CategoryCodeId == categoryId));
        }

        if (!string.IsNullOrWhiteSpace(filter.ContactKeyword))
        {
            var term = filter.ContactKeyword;
            query = query.Where(x => x.Contacts.Any(c => c.IsActive && (
                c.ContactName.Contains(term) ||
                (c.DepartmentName != null && c.DepartmentName.Contains(term)) ||
                (c.JobTitle != null && c.JobTitle.Contains(term)) ||
                (c.RoleName != null && c.RoleName.Contains(term)) ||
                (c.Phone != null && c.Phone.Contains(term)) ||
                (c.PhoneExtension != null && c.PhoneExtension.Contains(term)) ||
                (c.Mobile != null && c.Mobile.Contains(term)) ||
                (c.Email != null && c.Email.Contains(term)))));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.VendorName)
            .Skip((pageIndex - 1) * BatchSize)
            .Take(BatchSize)
            .Select(x => new
            {
                x.Id,
                x.VendorCode,
                x.VendorName,
                x.ShortName,
                x.TaxIdNumber,
                x.Phone,
                x.Email,
                x.Address,
                x.IsActive
            })
            .ToListAsync(cancellationToken);

        var ids = rows.Select(x => x.Id).ToList();
        var categoryRows = await _db.VendorCategories.AsNoTracking()
            .Where(x => ids.Contains(x.VendorId) && x.IsActive && x.CategoryCode != null)
            .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder)
            .Select(x => new { x.VendorId, Name = x.CategoryCode!.Name })
            .ToListAsync(cancellationToken);
        var categoryMap = categoryRows.GroupBy(x => x.VendorId).ToDictionary(x => x.Key, x => (IReadOnlyList<string>)x.Select(y => y.Name).Distinct().ToList());

        var contacts = await _db.VendorContacts.AsNoTracking()
            .Where(x => ids.Contains(x.VendorId) && x.IsActive)
            .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder).ThenBy(x => x.ContactName)
            .Select(x => new
            {
                x.VendorId,
                Item = new PwaVendorLookupContactViewModel
                {
                    ContactName = x.ContactName,
                    DepartmentName = x.DepartmentName,
                    JobTitle = x.JobTitle,
                    RoleName = x.RoleName,
                    Phone = x.Phone,
                    PhoneExtension = x.PhoneExtension,
                    Mobile = x.Mobile,
                    Email = x.Email,
                    IsPrimary = x.IsPrimary
                }
            })
            .ToListAsync(cancellationToken);
        var contactMap = contacts.GroupBy(x => x.VendorId).ToDictionary(x => x.Key, x => (IReadOnlyList<PwaVendorLookupContactViewModel>)x.Select(y => y.Item).ToList());

        var items = rows.Select(x => new PwaVendorLookupItemViewModel
        {
            Id = x.Id,
            VendorCode = x.VendorCode,
            VendorName = x.VendorName,
            ShortName = x.ShortName,
            TaxIdNumber = x.TaxIdNumber,
            Phone = x.Phone,
            Email = x.Email,
            Address = x.Address,
            IsActive = x.IsActive,
            CategoryNames = categoryMap.GetValueOrDefault(x.Id, Array.Empty<string>()),
            Contacts = contactMap.GetValueOrDefault(x.Id, Array.Empty<PwaVendorLookupContactViewModel>())
        }).ToList();

        return new PagedResult<PwaVendorLookupItemViewModel>
        {
            Items = items,
            TotalCount = totalCount,
            PageIndex = pageIndex,
            PageSize = BatchSize
        };
    }
}
