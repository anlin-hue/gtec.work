using System.Security.Claims;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using GTec.Procurix.Web.Services;

namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa"), Authorize, Route("Pwa/Notifications")]
public sealed class NotificationsController : Controller
{
    private readonly ApplicationDbContext _db; private readonly PwaWebPushKeyService _pushKeys; private readonly ILogger<NotificationsController> _logger;
    public NotificationsController(ApplicationDbContext db,PwaWebPushKeyService pushKeys,ILogger<NotificationsController> logger){_db=db;_pushKeys=pushKeys;_logger=logger;}
    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet("")]
    public async Task<IActionResult> Index(string tab="all",CancellationToken ct=default){var uid=UserId;if(string.IsNullOrWhiteSpace(uid))return Challenge();
        var q=_db.PwaNotificationRecipients.AsNoTracking().Where(x=>x.UserId==uid&&!x.IsHidden&&x.Notification.SendInApp&&x.Notification.Status=="Sent"); if(tab=="unread")q=q.Where(x=>!x.IsRead);
        ViewBag.Tab=tab; return View(await q.OrderByDescending(x=>x.Notification.SentAt??x.Notification.CreatedAt).Take(200).Include(x=>x.Notification).ToListAsync(ct));}
    [HttpGet("UnreadCount")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> UnreadCount(CancellationToken ct){var uid=UserId;if(string.IsNullOrWhiteSpace(uid))return Json(new{count=0});var count=await _db.PwaNotificationRecipients.CountAsync(x=>x.UserId==uid&&!x.IsHidden&&!x.IsRead&&x.Notification.SendInApp&&x.Notification.Status=="Sent",ct);Response.Headers.CacheControl="no-store, no-cache, must-revalidate";return Json(new{count});}
    // 通知清單與 Web Push 都統一走此入口：先標示已讀，再導向通知目標頁。
    // Web Push 的 notificationclick 只能以 URL 開啟頁面，因此這裡使用 GET 作為「開啟通知」動作。
    [HttpGet("Open/{id:long}")]
    public async Task<IActionResult> Open(long id,CancellationToken ct)
    {
        var uid=UserId;
        if(string.IsNullOrWhiteSpace(uid)) return Challenge();

        var item=await _db.PwaNotificationRecipients
            .Include(x=>x.Notification)
            .FirstOrDefaultAsync(x=>x.Id==id&&x.UserId==uid,ct);
        if(item==null) return NotFound();

        var now=DateTime.UtcNow;
        // 開啟通知只能把狀態往「已讀」推進，絕不允許 toggle 回未讀。
        if(!item.IsRead)
        {
            item.IsRead=true;
            item.ReadAt=now;
        }
        item.IsClicked=true;
        item.ClickedAt=now;
        await _db.SaveChangesAsync(ct);

        return LocalRedirect(string.IsNullOrWhiteSpace(item.Notification.TargetUrl)?"/Pwa/Notifications":item.Notification.TargetUrl);
    }

    // PWA 通知頁專用：先以 POST 明確標示已讀，再由 Client 導向 TargetUrl。
    [HttpPost("MarkRead/{id:long}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(long id,CancellationToken ct)
    {
        var uid=UserId;
        if(string.IsNullOrWhiteSpace(uid)) return Unauthorized(new { ok=false });

        var item=await _db.PwaNotificationRecipients
            .Include(x=>x.Notification)
            .FirstOrDefaultAsync(x=>x.Id==id&&x.UserId==uid,ct);
        if(item==null) return NotFound(new { ok=false });

        var now=DateTime.UtcNow;
        if(!item.IsRead)
        {
            item.IsRead=true;
            item.ReadAt=now;
        }
        item.IsClicked=true;
        item.ClickedAt=now;
        await _db.SaveChangesAsync(ct);
        var unreadCount=await _db.PwaNotificationRecipients.CountAsync(x=>x.UserId==uid&&!x.IsHidden&&!x.IsRead&&x.Notification.SendInApp&&x.Notification.Status=="Sent",ct);

        return Json(new {
            ok=true,
            isRead=item.IsRead,
            unreadCount,
            targetUrl=string.IsNullOrWhiteSpace(item.Notification.TargetUrl)?"/Pwa/Notifications":item.Notification.TargetUrl
        });
    }

    // 保留舊 POST route 相容既有連結／表單。
    [HttpPost("Read/{id:long}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Read(long id,CancellationToken ct) => await Open(id,ct);

    [HttpPost("ReadAll"),ValidateAntiForgeryToken]
    public async Task<IActionResult> ReadAll(CancellationToken ct)
    {
        var uid=UserId;
        if(string.IsNullOrWhiteSpace(uid)) return Challenge();
        var now=DateTime.UtcNow;
        await _db.PwaNotificationRecipients
            .Where(x=>x.UserId==uid&&!x.IsHidden&&!x.IsRead&&x.Notification.SendInApp&&x.Notification.Status=="Sent")
            .ExecuteUpdateAsync(setters=>setters
                .SetProperty(x=>x.IsRead,true)
                .SetProperty(x=>x.ReadAt,now),ct);

        if(Request.Headers.Accept.Any(x=>x?.Contains("application/json",StringComparison.OrdinalIgnoreCase)==true))
            return Json(new { ok=true, count=0, unreadCount=0 });
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Hide/{id:long}"),ValidateAntiForgeryToken]
    public async Task<IActionResult> Hide(long id,CancellationToken ct)
    {
        var uid=UserId;
        if(string.IsNullOrWhiteSpace(uid)) return Unauthorized(new { ok=false });
        var item=await _db.PwaNotificationRecipients.FirstOrDefaultAsync(x=>x.Id==id&&x.UserId==uid,ct);
        if(item==null) return NotFound(new { ok=false });

        var now=DateTime.UtcNow;
        if(!item.IsRead)
        {
            item.IsRead=true;
            item.ReadAt=now;
        }
        item.IsHidden=true;
        item.HiddenAt=now;
        await _db.SaveChangesAsync(ct);

        var unreadCount=await _db.PwaNotificationRecipients.CountAsync(x=>x.UserId==uid&&!x.IsHidden&&!x.IsRead&&x.Notification.SendInApp&&x.Notification.Status=="Sent",ct);
        return Json(new { ok=true, unreadCount });
    }

    [HttpPost("HideAll"),ValidateAntiForgeryToken]
    public async Task<IActionResult> HideAll(CancellationToken ct)
    {
        var uid=UserId;
        if(string.IsNullOrWhiteSpace(uid)) return Unauthorized(new { ok=false });
        var now=DateTime.UtcNow;
        await _db.PwaNotificationRecipients
            .Where(x=>x.UserId==uid&&!x.IsHidden&&x.Notification.SendInApp&&x.Notification.Status=="Sent")
            .ExecuteUpdateAsync(setters=>setters
                .SetProperty(x=>x.IsRead,true)
                .SetProperty(x=>x.ReadAt,x=>x.ReadAt??now)
                .SetProperty(x=>x.IsHidden,true)
                .SetProperty(x=>x.HiddenAt,now),ct);
        return Json(new { ok=true, unreadCount=0 });
    }

    [HttpGet("Push/PublicKey")]
    public async Task<IActionResult> PublicKey(CancellationToken ct){var key=await _pushKeys.GetAsync(ct);return Json(new{publicKey=key.PublicKey});}
    public sealed record SubscribeRequest(string Endpoint,string P256dh,string Auth,string? DeviceName);
    [HttpPost("Push/Subscribe")]
    public async Task<IActionResult> Subscribe([FromBody]SubscribeRequest request,CancellationToken ct)
    {
        var uid=UserId;
        if(string.IsNullOrWhiteSpace(uid)) return Unauthorized(new { message = "登入狀態已失效，請重新登入後再啟用通知。" });
        if(string.IsNullOrWhiteSpace(request.Endpoint)||string.IsNullOrWhiteSpace(request.P256dh)||string.IsNullOrWhiteSpace(request.Auth))
            return BadRequest(new { message = "瀏覽器提供的推播訂閱資料不完整。" });

        var endpoint=request.Endpoint.Trim();
        if(endpoint.Length>2000) return BadRequest(new { message = "此裝置的推播 Endpoint 長度超過系統限制。" });
        var p256dh=request.P256dh.Trim();
        var auth=request.Auth.Trim();
        var deviceName=string.IsNullOrWhiteSpace(request.DeviceName)?"PWA Device":request.DeviceName.Trim();
        if(deviceName.Length>200) deviceName=deviceName[..200];
        var userAgent=Request.Headers.UserAgent.ToString();
        if(userAgent.Length>1000) userAgent=userAgent[..1000];

        try
        {
            var now=DateTime.UtcNow;
            var row=await _db.PwaPushSubscriptions.FirstOrDefaultAsync(x=>x.Endpoint==endpoint,ct);
            if(row==null)
            {
                row=new PwaPushSubscription{UserId=uid,Endpoint=endpoint,P256dh=p256dh,Auth=auth,DeviceName=deviceName,UserAgent=userAgent,CreatedAt=now,LastUsedAt=now,IsActive=true};
                _db.PwaPushSubscriptions.Add(row);
            }
            else
            {
                row.UserId=uid;row.P256dh=p256dh;row.Auth=auth;row.DeviceName=deviceName;row.UserAgent=userAgent;row.IsActive=true;row.DisabledAt=null;row.LastUsedAt=now;
            }
            await _db.SaveChangesAsync(ct);
            var activeCount=await _db.PwaPushSubscriptions.CountAsync(x=>x.UserId==uid&&x.IsActive,ct);
            return Json(new{ok=true,subscriptionId=row.Id,activeDeviceCount=activeCount});
        }
        catch(DbUpdateException ex)
        {
            // Endpoint 有唯一索引；若同一裝置因瀏覽器重複送出 Subscribe，另一個請求可能先完成 INSERT。
            // 這種 race condition 應視為 idempotent upsert，而不是回傳錯誤。
            _logger.LogWarning(ex,"Concurrent PWA push subscription upsert detected for user {UserId}; retrying as update.",uid);
            _db.ChangeTracker.Clear();
            try
            {
                var row=await _db.PwaPushSubscriptions.FirstOrDefaultAsync(x=>x.Endpoint==endpoint,ct);
                if(row==null) throw;
                var now=DateTime.UtcNow;
                row.UserId=uid;row.P256dh=p256dh;row.Auth=auth;row.DeviceName=deviceName;row.UserAgent=userAgent;row.IsActive=true;row.DisabledAt=null;row.LastUsedAt=now;
                await _db.SaveChangesAsync(ct);
                var activeCount=await _db.PwaPushSubscriptions.CountAsync(x=>x.UserId==uid&&x.IsActive,ct);
                return Json(new{ok=true,subscriptionId=row.Id,activeDeviceCount=activeCount});
            }
            catch(Exception retryEx)
            {
                _logger.LogError(retryEx,"Unable to recover PWA push subscription upsert for user {UserId}.",uid);
                return StatusCode(StatusCodes.Status500InternalServerError,new { message = "伺服器無法儲存此裝置的推播訂閱，請確認通知資料表已建立，或查看伺服器紀錄。" });
            }
        }
        catch(Exception ex)
        {
            _logger.LogError(ex,"Unexpected error while saving PWA push subscription for user {UserId}.",uid);
            return StatusCode(StatusCodes.Status500InternalServerError,new { message = "儲存推播訂閱時發生伺服器錯誤。" });
        }
    }
    [HttpGet("Push/Devices")]
    public async Task<IActionResult> Devices(CancellationToken ct)
    {
        var uid=UserId;
        if(string.IsNullOrWhiteSpace(uid)) return Unauthorized();
        var devices=await _db.PwaPushSubscriptions.AsNoTracking()
            .Where(x=>x.UserId==uid&&x.IsActive)
            .OrderByDescending(x=>x.LastUsedAt??x.CreatedAt)
            .Select(x=>new { x.Id,x.DeviceName,x.CreatedAt,x.LastUsedAt })
            .ToListAsync(ct);
        return Json(new { count=devices.Count,devices });
    }

    public sealed record UnsubscribeRequest(string Endpoint);
    [HttpPost("Push/Unsubscribe"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Unsubscribe([FromBody]UnsubscribeRequest request,CancellationToken ct)
    {
        var uid=UserId;
        if(string.IsNullOrWhiteSpace(uid)) return Unauthorized(new { ok=false });
        if(string.IsNullOrWhiteSpace(request.Endpoint)) return Json(new { ok=true });

        var endpoint=request.Endpoint.Trim();
        var row=await _db.PwaPushSubscriptions.FirstOrDefaultAsync(x=>x.UserId==uid&&x.Endpoint==endpoint,ct);
        if(row!=null)
        {
            row.IsActive=false;
            row.DisabledAt=DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
        return Json(new{ok=true});
    }
}
