using GTec.Infrastructure.Persistence;
using GTec.Application.Documents;
using GTec.Application.Iso;
using GTec.Procurix.Web.Models.DocumentDashboards;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Infrastructure.DocumentDashboards;

public sealed partial class ModuleDashboardQuery(ApplicationDbContext db, IInternalDocumentCategoryService categories, IIsoRecordAccessService recordAccess)
{
    private static string Drill(string landing, string name, string value) => QueryHelpers.AddQueryString(landing, new Dictionary<string, string?> { [name] = value, ["ShowAll"] = "true", ["PageIndex"] = "1" });
    private static async Task FillRowsAsync(ModuleDashboardViewModel model, IQueryable<DashboardRow> query, CancellationToken ct)
    {
        var f = model.Filter;
        model.TotalCount = await query.CountAsync(ct);
        f.PageIndex = Math.Min(f.PageIndex, model.TotalPages);
        var desc = f.SortDirection == "desc";
        // Explicit whitelist; all sorts have stable tie breakers across ISO sources.
        IOrderedQueryable<DashboardRow> sorted = f.SortField switch
        {
            "DocumentCode" => desc ? query.OrderByDescending(x => x.Code) : query.OrderBy(x => x.Code),
            "DocumentName" => desc ? query.OrderByDescending(x => x.Name) : query.OrderBy(x => x.Name),
            "CurrentVersionNo" => desc ? query.OrderByDescending(x => x.Version) : query.OrderBy(x => x.Version),
            "CurrentPublishDate" => desc ? query.OrderByDescending(x => x.PublishDate) : query.OrderBy(x => x.PublishDate),
            "RequestDate" => desc ? query.OrderByDescending(x => x.Date) : query.OrderBy(x => x.Date),
            "Status" => desc ? query.OrderByDescending(x => x.Status) : query.OrderBy(x => x.Status),
            _ => desc ? query.OrderByDescending(x => x.UpdatedAt) : query.OrderBy(x => x.UpdatedAt)
        };
        if (!new[] { "DocumentCode", "DocumentName", "CurrentVersionNo", "CurrentPublishDate", "RequestDate", "Status", "UpdatedAt" }.Contains(f.SortField)) f.SortField = "UpdatedAt";
        model.Rows = await sorted.ThenBy(x => x.Kind).ThenByDescending(x => x.Id)
            .Skip(f.FullResults ? (f.PageIndex - 1) * f.PageSize : 0).Take(f.FullResults ? f.PageSize : 10).ToListAsync(ct);
    }
}
