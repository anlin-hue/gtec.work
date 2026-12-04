using System.Security.Claims;
using System.Net;
using System.Text.Json;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebPush;
using GTec.Domain.Identity;
using GTec.Procurix.Web.Services;

namespace GTec.Procurix.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "Admin.SystemSettings.View")]
public sealed class NotificationsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly PwaWebPushKeyService _pushKeys;
    public NotificationsController(ApplicationDbContext db, PwaWebPushKeyService pushKeys)
    { _db = db; _pushKeys = pushKeys; }

    public async Task<IActionResult> Index(string? keyword, string? status, int pageIndex = 1, int pageSize = 20, CancellationToken ct = default)
    {
        pageIndex = Math.Max(1, pageIndex);
        pageSize = new[] { 10, 20, 50, 100 }.Contains(pageSize) ? pageSize : 20;

        var query = _db.PwaNotifications.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim();
            query = query.Where(x => x.Title.Contains(term) || x.Body.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(x => x.Status == status);
        }

        var totalCount = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new NotificationListItemViewModel
            {
                Id = x.Id,
                Title = x.Title,
                NotificationType = x.NotificationType,
                AudienceType = x.AudienceType,
                Status = x.Status,
                CreatedAt = x.CreatedAt,
                SentAt = x.SentAt,
                RecipientCount = x.Recipients.Count,
                ReadCount = x.Recipients.Count(r => r.IsRead)
            })
            .ToListAsync(ct);

        return View(new NotificationIndexViewModel
        {
            Items = rows,
            Keyword = keyword,
            Status = status,
            PageIndex = pageIndex,
            PageSize = pageSize,
            TotalCount = totalCount
        });
    }

    [HttpGet]
    [Authorize(Policy = "Admin.SystemSettings.Edit")]
    public async Task<IActionResult> Create(CancellationToken ct) => View(await BuildModelAsync(new NotificationCreateViewModel(), ct));

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "Admin.SystemSettings.Edit")]
    public async Task<IActionResult> Create(NotificationCreateViewModel model, string submitAction, CancellationToken ct)
    {
        if (model.AudienceType != "All" && string.IsNullOrWhiteSpace(model.AudienceValue)) ModelState.AddModelError(nameof(model.AudienceValue), "請選擇發送對象。");
        if (!ModelState.IsValid) return View(await BuildModelAsync(model, ct));
        var entity = new PwaNotification {
            Title=model.Title.Trim(), Body=model.Body.Trim(), NotificationType=model.NotificationType, TargetUrl=NormalizeTarget(model.TargetUrl),
            AudienceType=model.AudienceType, AudienceValue=model.AudienceType=="All"?null:model.AudienceValue,
            SendInApp=model.SendInApp, SendPush=model.SendPush, CreatedById=User.FindFirstValue(ClaimTypes.NameIdentifier), CreatedAt=DateTime.UtcNow,
            ScheduledAt=model.SendNow?null:model.ScheduledAt?.ToUniversalTime(), Status="Draft"
        };
        _db.PwaNotifications.Add(entity); await _db.SaveChangesAsync(ct);
        if (string.Equals(submitAction,"send",StringComparison.OrdinalIgnoreCase)) await SendAsync(entity, ct);
        TempData["NotificationSuccess"] = entity.Status=="Sent" ? "通知已發送。" : "通知已儲存。";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "Admin.SystemSettings.Edit")]
    public async Task<IActionResult> Send(long id, CancellationToken ct)
    {
        var n=await _db.PwaNotifications.FirstOrDefaultAsync(x=>x.Id==id,ct); if(n==null)return NotFound();
        await SendAsync(n,ct); TempData["NotificationSuccess"]="通知已發送。"; return RedirectToAction(nameof(Index));
    }

    private async Task SendAsync(PwaNotification n, CancellationToken ct)
    {
        n.Status="Sending"; await _db.SaveChangesAsync(ct);
        var userIds=await ResolveRecipientsAsync(n,ct);
        var existing=await _db.PwaNotificationRecipients.Where(x=>x.NotificationId==n.Id).Select(x=>x.UserId).ToListAsync(ct);
        foreach(var uid in userIds.Except(existing)) _db.PwaNotificationRecipients.Add(new(){NotificationId=n.Id,UserId=uid,PushStatus=n.SendPush?"Pending":"Skipped"});
        await _db.SaveChangesAsync(ct);
        if(n.SendPush) await SendPushAsync(n,userIds,ct);
        n.Status="Sent"; n.SentAt=DateTime.UtcNow; await _db.SaveChangesAsync(ct);
    }

    private async Task<List<string>> ResolveRecipientsAsync(PwaNotification n,CancellationToken ct)
    {
        IQueryable<User> q=_db.Users.AsNoTracking();
        var selected=(n.AudienceValue ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if(n.AudienceType=="User" && selected.Length>0)
        {
            q=q.Where(x=>selected.Contains(x.Id));
        }
        else if(n.AudienceType=="Role" && selected.Length>0)
        {
            var ids=_db.UserRoles.Where(ur=>selected.Contains(ur.RoleId)).Select(ur=>ur.UserId);
            q=q.Where(u=>ids.Contains(u.Id));
        }
        else if(n.AudienceType=="Department" && selected.Length>0)
        {
            var ids=from up in _db.UserProfiles
                    join e in _db.Employees on up.EmployeeId equals (int?)e.Id
                    where up.IsActive && e.IsActive && selected.Contains(e.DepartmentId)
                    select up.UserId;
            q=q.Where(u=>ids.Contains(u.Id));
        }
        return await q.Select(x=>x.Id).Distinct().ToListAsync(ct);
    }

    private async Task SendPushAsync(PwaNotification n,List<string> users,CancellationToken ct)
    {
        var keyMaterial = await _pushKeys.GetAsync(ct);
        var subs=await _db.PwaPushSubscriptions
            .Where(x=>users.Contains(x.UserId)&&x.IsActive)
            .OrderBy(x=>x.UserId).ThenBy(x=>x.Id)
            .ToListAsync(ct);

        var recipients=await _db.PwaNotificationRecipients
            .Where(x=>x.NotificationId==n.Id)
            .ToDictionaryAsync(x=>x.UserId,ct);
        var subscriptionsByUser=subs.GroupBy(x=>x.UserId).ToDictionary(g=>g.Key,g=>g.ToList());
        var client=new WebPushClient();
        var vapid=new VapidDetails(keyMaterial.Subject,keyMaterial.PublicKey,keyMaterial.PrivateKey);

        foreach(var uid in users)
        {
            if(!recipients.TryGetValue(uid,out var recipient)) continue;
            if(!subscriptionsByUser.TryGetValue(uid,out var userSubs) || userSubs.Count==0)
            {
                recipient.PushStatus="NoSubscription";
                recipient.PushError=null;
                continue;
            }

            var sent=0;
            var failed=0;
            var errors=new List<string>();
            foreach(var sub in userSubs)
            {
                var openUrl=$"/Pwa/Notifications/Open/{recipient.Id}";
                var payload=JsonSerializer.Serialize(new { title=n.Title, body=n.Body, url=openUrl, icon="/pwa/icons/gtec-app-192.png", badge="/pwa/icons/gtec-app-192.png", tag=$"gtec-notification-{n.Id}" });
                try
                {
                    await client.SendNotificationAsync(new PushSubscription(sub.Endpoint,sub.P256dh,sub.Auth),payload,vapid);
                    sub.LastUsedAt=DateTime.UtcNow;
                    sent++;
                }
                catch(WebPushException ex)
                {
                    failed++;
                    if(ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                    {
                        sub.IsActive=false;
                        sub.DisabledAt=DateTime.UtcNow;
                    }
                    errors.Add($"{sub.DeviceName??"PWA Device"}: {ex.Message}");
                }
                catch(Exception ex)
                {
                    failed++;
                    errors.Add($"{sub.DeviceName??"PWA Device"}: {ex.Message}");
                }
            }

            recipient.PushSentAt=sent>0?DateTime.UtcNow:null;
            recipient.PushStatus=sent>0 && failed==0 ? "Sent" : sent>0 ? "Partial" : "Failed";
            var pushError=errors.Count==0?null:string.Join(" | ",errors);
            recipient.PushError=pushError is { Length: > 1000 } ? pushError[..1000] : pushError;
        }
        await _db.SaveChangesAsync(ct);
    }

    private async Task<NotificationCreateViewModel> BuildModelAsync(NotificationCreateViewModel m,CancellationToken ct)
    {
        m.Users=await (from u in _db.Users.AsNoTracking() join p in _db.UserProfiles.AsNoTracking() on u.Id equals p.UserId into ps from p in ps.DefaultIfEmpty() join e in _db.Employees.AsNoTracking() on p.EmployeeId equals (int?)e.Id into es from e in es.DefaultIfEmpty() orderby e.DisplayName,u.Email select new SelectListItem { Value=u.Id, Text=e.DisplayName ?? p.DisplayNameOverride ?? u.Email ?? u.UserName ?? u.Id }).ToListAsync(ct);
        m.Roles=await _db.Roles.AsNoTracking().OrderBy(x=>x.Name).Select(x=>new SelectListItem{Value=x.Id,Text=x.Name??x.Id}).ToListAsync(ct);
        m.Departments=await _db.Departments.AsNoTracking().Where(x=>x.IsActive).OrderBy(x=>x.SortOrder).ThenBy(x=>x.DepartmentName).Select(x=>new SelectListItem{Value=x.DepartmentCode,Text=x.DepartmentName}).ToListAsync(ct);
        m.PwaTargets =
        [
            new SelectListItem { Value = "/Pwa/Home", Text = "首頁（HomeController）" },
            new SelectListItem { Value = "/Pwa/Notifications", Text = "通知（NotificationsController）" },
            new SelectListItem { Value = "/Pwa/CompanyDocuments", Text = "公司文件（CompanyDocumentsController）" },
            new SelectListItem { Value = "/Pwa/Iso", Text = "ISO 文件庫（IsoController）" },
            new SelectListItem { Value = "/Pwa/Materials", Text = "資材查詢（MaterialsController）" },
            new SelectListItem { Value = "/Pwa/Vendors", Text = "供應商查詢（VendorsController）" },
            new SelectListItem { Value = "/Pwa/Profile", Text = "個人檔案（ProfileController）" },
            new SelectListItem { Value = "/Pwa/Settings", Text = "設定（SettingsController）" },
            new SelectListItem { Value = "/Pwa/Environment", Text = "裝置權限（EnvironmentController）" }
        ];
        return m;
    }
    private static string? NormalizeTarget(string? url) => string.IsNullOrWhiteSpace(url)?null:(url.StartsWith("/Pwa/",StringComparison.OrdinalIgnoreCase)?url.Trim():"/Pwa/Home");
}
