using GTec.Procurix.Web.Models.DocumentDashboards;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Infrastructure.DocumentDashboards;
public sealed partial class ModuleDashboardQuery
{
    public async Task<ModuleDashboardViewModel> FormsAsync(FormDashboardFilter f, string landing, CancellationToken ct)
    {
        f.Normalize();
        var m = new ModuleDashboardViewModel { Module = "Forms", TitleKey = "Sidebar.FormOverview", EmptyKey = "Dashboard.Empty.Forms", LandingUrl = landing, Filter = f };
        // PaymentRequestsController allows all authenticated users to view the formal request list.
        var visible = db.ElectronicPaymentRequests.AsNoTracking();
        m.Metrics.Add(new("Dashboard.Total", await visible.CountAsync(ct), Drill(landing, "ShowAll", "true")));
        m.Metrics.Add(new("Dashboard.Pending", await visible.CountAsync(x => x.Status == "PENDING_APPROVAL" || x.Status == "SENT_TO_FINANCE", ct), Drill(landing, "Status", "Pending")));
        m.Metrics.Add(new("Dashboard.Completed", await visible.CountAsync(x => x.Status == "PAID", ct), Drill(landing, "Status", "PAID")));
        var since = DateTime.UtcNow.AddHours(8).Date.AddDays(-30);
        m.Metrics.Add(new("Dashboard.RecentCreated", await visible.CountAsync(x => x.RequestDate >= since, ct), Drill(landing, "DateFrom", since.ToString("yyyy-MM-dd"))));
        m.QuickLinks.Add(new("Sidebar.PaymentRequests", "/ElectronicForms/PaymentRequests/Index"));
        m.QuickLinks.Add(new("Dashboard.CreatePayment", "/ElectronicForms/PaymentRequests/Create"));
        foreach (var type in await visible.Select(x => x.RequestType).Distinct().OrderBy(x => x).ToListAsync(ct)) m.Types.Add(new(type, "Dashboard.Type." + type));
        m.Statuses.Add(new("Pending", "Dashboard.Pending"));
        foreach (var status in new[] { "DRAFT", "PENDING_APPROVAL", "SENT_TO_FINANCE", "PAID", "CANCELLED", "VOIDED" }) m.Statuses.Add(new(status, "Dashboard.Status." + status));
        var query = from request in visible
                    join userJoin in db.Users.AsNoTracking() on request.CreatedById equals userJoin.Id into users
                    from user in users.DefaultIfEmpty()
                    join profileJoin in db.UserProfiles.AsNoTracking() on request.CreatedById equals profileJoin.UserId into profiles
                    from profile in profiles.DefaultIfEmpty()
                    join employeeJoin in db.Employees.AsNoTracking() on profile.EmployeeId equals employeeJoin.Id into employees
                    from employee in employees.DefaultIfEmpty()
                    select new DashboardRow
                    {
                        Id = request.Id, Kind = "Payment", Code = request.RequestNo, Name = request.PaymentTarget,
                        Category = "", Type = request.RequestType, Version = null, Status = request.Status,
                        Applicant = employee != null && employee.DisplayName != "" ? employee.DisplayName
                            : profile != null && profile.DisplayNameOverride != null && profile.DisplayNameOverride != "" ? profile.DisplayNameOverride
                            : user != null ? user.UserName : null,
                        Date = request.RequestDate, PublishDate = null, UpdatedAt = request.UpdatedAt ?? request.CreatedAt
                    };
        if (!string.IsNullOrWhiteSpace(f.Keyword)) { var k = f.Keyword; query = query.Where(x => (x.Code != null && x.Code.Contains(k)) || x.Name.Contains(k) || (x.Applicant != null && x.Applicant.Contains(k))); }
        if (!string.IsNullOrWhiteSpace(f.RequestType)) query = query.Where(x => x.Type == f.RequestType);
        if (!string.IsNullOrWhiteSpace(f.Applicant)) query = query.Where(x => x.Applicant != null && x.Applicant.Contains(f.Applicant));
        if (f.Status == "Pending") query = query.Where(x => x.Status == "PENDING_APPROVAL" || x.Status == "SENT_TO_FINANCE");
        else if (!string.IsNullOrWhiteSpace(f.Status)) query = query.Where(x => x.Status == f.Status);
        if (f.DateFrom.HasValue) query = query.Where(x => x.Date >= f.DateFrom);
        if (f.DateTo.HasValue) { var end = f.DateTo.Value.AddDays(1); query = query.Where(x => x.Date < end); }
        await FillRowsAsync(m, query, ct);
        return m;
    }
}
