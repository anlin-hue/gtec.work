using GTec.Procurix.Web.Models.DocumentDashboards;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Infrastructure.DocumentDashboards;
public sealed partial class ModuleDashboardQuery
{
    public async Task<ModuleDashboardViewModel> IsoAsync(IsoDashboardFilter f, string landing, bool canLibrary, bool canManage, bool canRecords, string? userId, CancellationToken ct)
    {
        f.Normalize();
        var m = new ModuleDashboardViewModel { Module = "Iso", TitleKey = "Sidebar.IsoOverview", EmptyKey = "Dashboard.Empty.Iso", LandingUrl = landing, Filter = f };
        var standards = db.IsoDocumentMasters.AsNoTracking().Where(x => x.DeletedAt == null && x.IsActive && canLibrary);
        if (!canManage) standards = standards.Where(x => x.Status == "Published");
        var records = db.IsoRecordDocuments.AsNoTracking().Where(x => x.DeletedAt == null && x.IsActive && canRecords);
        if (canRecords)
        {
            var ids = await recordAccess.GetAccessibleRecordDocumentIdsAsync(userId, "View", ct);
            if (ids != null) records = records.Where(x => ids.Contains(x.Id));
        }
        var standardRows = standards.Select(x => new DashboardRow
        {
            Id = x.Id, Kind = x.IsForm ? "IsoForm" : "IsoStandard", Code = x.DocumentCode, Name = x.DocumentName,
            Type = x.IsForm ? "Form" : x.DocumentType, Category = "", Version = x.CurrentVersionNo,
            Status = x.Status, Date = x.CreatedAt, PublishDate = x.CurrentPublishDate, UpdatedAt = x.UpdatedAt ?? x.CreatedAt
        });
        var recordRows = records.Select(x => new DashboardRow
        {
            Id = x.Id, Kind = "IsoRecord", Code = x.RecordNo, Name = x.RecordTitle, Type = "Record", Category = "",
            Version = x.CurrentVersionNo, Status = x.Status, Date = x.RecordDate, PublishDate = x.RecordDate, UpdatedAt = x.UpdatedAt ?? x.CreatedAt
        });
        var visible = standardRows.Concat(recordRows);
        m.Metrics.Add(new("Dashboard.Total", await visible.CountAsync(ct), Drill(landing, "ShowAll", "true")));
        if (canLibrary)
        {
            m.Metrics.Add(new("Dashboard.IsoStandards", await standards.CountAsync(x => !x.IsForm, ct), Drill(landing, "Type", "Standards")));
            m.Metrics.Add(new("Dashboard.IsoForms", await standards.CountAsync(x => x.IsForm, ct), Drill(landing, "Type", "Forms")));
            if (canManage) m.QuickLinks.Add(new("Sidebar.IsoStandards", "/Iso/Documents/Index?key=iso_02"));
            // The existing library route is available to read-only users as well.
            else m.QuickLinks.Add(new("Dashboard.IsoLibrary", "/Iso/Documents/Index?key=iso_02"));
            m.Types.Add(new("Standards", "Dashboard.IsoStandards")); m.Types.Add(new("Forms", "Dashboard.IsoForms"));
            foreach (var type in await standards.Where(x => !x.IsForm).Select(x => x.DocumentType).Distinct().OrderBy(x => x).ToListAsync(ct))
                m.Types.Add(new(type, "Dashboard.Type." + type));
        }
        if (canRecords)
        {
            m.Metrics.Add(new("Dashboard.IsoRecords", await records.CountAsync(ct), Drill(landing, "Type", "Records")));
            m.QuickLinks.Add(new("Sidebar.IsoRecords", "/Iso/RecordDocuments/Index?key=iso_record_02"));
            m.Types.Add(new("Records", "Dashboard.IsoRecords"));
        }
        foreach (var status in new[] { "Draft", "Published", "Archived" })
            m.Metrics.Add(new("Dashboard.Status." + status, await visible.CountAsync(x => x.Status == status, ct), Drill(landing, "Status", status)));
        foreach (var status in (await visible.Select(x => x.Status).Distinct().ToListAsync(ct)).Union(new[] { "Draft", "Published", "Archived" }).OrderBy(x => x)) m.Statuses.Add(new(status, "Dashboard.Status." + status));
        if (!string.IsNullOrWhiteSpace(f.Keyword))
        {
            var k = f.Keyword;
            standards = standards.Where(x => x.DocumentCode.Contains(k) || x.DocumentName.Contains(k) || (x.DocumentNameEn != null && x.DocumentNameEn.Contains(k)) || (x.CurrentVersionNo != null && x.CurrentVersionNo.Contains(k)));
            records = records.Where(x => x.RecordNo.Contains(k) || x.RecordTitle.Contains(k) || x.FormName.Contains(k) || x.FormCode.Contains(k) || (x.CurrentVersionNo != null && x.CurrentVersionNo.Contains(k)));
        }
        // Build from the filtered entity sources before combining to keep scopes in SQL.
        var query = standards.Select(x => new DashboardRow
        {
            Id = x.Id, Kind = x.IsForm ? "IsoForm" : "IsoStandard", Code = x.DocumentCode, Name = x.DocumentName,
            Type = x.IsForm ? "Form" : x.DocumentType, Category = "", Version = x.CurrentVersionNo, Status = x.Status,
            Date = x.CreatedAt, PublishDate = x.CurrentPublishDate, UpdatedAt = x.UpdatedAt ?? x.CreatedAt
        }).Concat(records.Select(x => new DashboardRow
        {
            Id = x.Id, Kind = "IsoRecord", Code = x.RecordNo, Name = x.RecordTitle, Type = "Record", Category = "", Version = x.CurrentVersionNo,
            Status = x.Status, Date = x.RecordDate, PublishDate = x.RecordDate, UpdatedAt = x.UpdatedAt ?? x.CreatedAt
        }));
        if (f.Type == "Standards") query = query.Where(x => x.Kind == "IsoStandard");
        else if (f.Type == "Records") query = query.Where(x => x.Kind == "IsoRecord");
        else if (f.Type == "Forms") query = query.Where(x => x.Kind == "IsoForm");
        else if (!string.IsNullOrWhiteSpace(f.Type)) query = query.Where(x => x.Kind == "IsoStandard" && x.Type == f.Type);
        if (!string.IsNullOrWhiteSpace(f.Version)) query = query.Where(x => x.Version == f.Version);
        if (!string.IsNullOrWhiteSpace(f.Status)) query = query.Where(x => x.Status == f.Status);
        if (f.DateFrom.HasValue) { var start = f.DateFrom.Value.AddHours(-8); query = query.Where(x => x.UpdatedAt >= start); }
        if (f.DateTo.HasValue) { var end = f.DateTo.Value.AddDays(1).AddHours(-8); query = query.Where(x => x.UpdatedAt < end); }
        await FillRowsAsync(m, query, ct);
        return m;
    }
}
