using GTec.Procurix.Web.Models.DocumentDashboards;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Infrastructure.DocumentDashboards;
public sealed partial class ModuleDashboardQuery
{
    public async Task<ModuleDashboardViewModel> CompanyAsync(CompanyDashboardFilter f, string landing, CancellationToken ct)
    {
        f.Normalize();
        var m = new ModuleDashboardViewModel { Module = "Company", TitleKey = "Sidebar.CompanyOverview", EmptyKey = "Dashboard.Empty.Company", LandingUrl = landing, Filter = f };
        // Identical visibility predicate to the existing InternalDocumentAccessService.
        var visible = db.InternalDocumentMasters.AsNoTracking().Where(x => x.DeletedAt == null && x.IsActive
            && (x.AccessScope == "INTERNAL" || x.AccessScope == "DEPARTMENT" || x.Permissions.Any(p => p.IsActive && p.DeletedAt == null && p.CanView)));
        m.Metrics.Add(new("Dashboard.ActiveTotal", await visible.CountAsync(x => x.Status != "Archived", ct), Drill(landing, "Status", "Active")));
        foreach (var status in new[] { "Draft", "Published", "Archived" })
        {
            m.Metrics.Add(new("Dashboard.Status." + status, await visible.CountAsync(x => x.Status == status, ct), Drill(landing, "Status", status)));
            m.Statuses.Add(new(status, "Dashboard.Status." + status));
        }
        m.Statuses.Insert(0, new("Active", "Dashboard.ActiveTotal"));
        var categoryRows = await db.InternalDocumentCategories.AsNoTracking().Where(x => x.IsActive && x.DeletedAt == null).ToListAsync(ct);
        var roots = await categories.GetRootNavigationItemsAsync(ct);
        foreach (var root in roots)
        {
            var ids = new HashSet<int> { root.Id };
            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var c in categoryRows.Where(x => x.ParentCategoryId.HasValue && ids.Contains(x.ParentCategoryId.Value))) changed |= ids.Add(c.Id);
            }
            var tree = ids.ToArray();
            var count = await visible.CountAsync(x => tree.Contains(x.CategoryId) && x.DocumentType == root.DocumentType, ct);
            var textKey = root.DocumentType == "SOP" ? "Documents.SopSupport.Main" : "Documents.Type." + root.DocumentType;
            m.QuickLinks.Add(new(textKey, $"/Documents/Documents/Index?RootCategoryId={root.Id}&key={Uri.EscapeDataString(root.NavigationKey)}", count));
        }
        foreach (var type in roots.Select(x => x.DocumentType).Distinct()) m.Types.Add(new(type, type == "SOP" ? "Documents.SopSupport.Main" : "Documents.Type." + type));
        foreach (var category in categoryRows.OrderBy(x => x.SortOrder).ThenBy(x => x.CategoryCode))
            m.Categories.Add(new(category.Id.ToString(), "", category.CategoryName));
        var query = visible;
        if (!string.IsNullOrWhiteSpace(f.Keyword))
        {
            var k = f.Keyword;
            query = query.Where(x => (x.DocumentCode != null && x.DocumentCode.Contains(k)) || x.DocumentName.Contains(k)
                || (x.DocumentNameEn != null && x.DocumentNameEn.Contains(k)) || (x.Description != null && x.Description.Contains(k))
                || (x.CurrentVersionNo != null && x.CurrentVersionNo.Contains(k)));
        }
        if (!string.IsNullOrWhiteSpace(f.DocumentType)) query = query.Where(x => x.DocumentType == f.DocumentType);
        if (f.CategoryId.HasValue)
        {
            var ids = new HashSet<int> { f.CategoryId.Value };
            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var c in categoryRows.Where(x => x.ParentCategoryId.HasValue && ids.Contains(x.ParentCategoryId.Value))) changed |= ids.Add(c.Id);
            }
            var tree = ids.ToArray(); query = query.Where(x => tree.Contains(x.CategoryId));
        }
        if (f.Status == "Active") query = query.Where(x => x.Status != "Archived");
        else if (!string.IsNullOrWhiteSpace(f.Status)) query = query.Where(x => x.Status == f.Status);
        if (f.DateFrom.HasValue) { var start = f.DateFrom.Value.AddHours(-8); query = query.Where(x => (x.UpdatedAt ?? x.CreatedAt) >= start); }
        if (f.DateTo.HasValue) { var end = f.DateTo.Value.AddDays(1).AddHours(-8); query = query.Where(x => (x.UpdatedAt ?? x.CreatedAt) < end); }
        await FillRowsAsync(m, query.Select(x => new DashboardRow
        {
            Id = x.Id, Kind = "Company", Code = x.DocumentCode, Name = x.DocumentName, Category = x.Category.CategoryName,
            Type = x.DocumentType, Version = x.CurrentVersionNo, Status = x.Status, Date = x.CreatedAt,
            PublishDate = x.CurrentPublishDate, UpdatedAt = x.UpdatedAt ?? x.CreatedAt
        }), ct);
        return m;
    }
}
