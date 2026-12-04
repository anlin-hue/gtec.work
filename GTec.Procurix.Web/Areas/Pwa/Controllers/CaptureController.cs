using GTec.Application.Inventory;
using System.Security.Claims;
using GTec.Application.Inventory.Capture;
using GTec.Domain.Inventory;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Areas.Pwa.Controllers;

[Area("Pwa"), Authorize, Route("Pwa/Capture")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CaptureController(ApplicationDbContext db, ICaptureAccessService access, ICaptureSessionService sessions,
    ICaptureDraftService drafts, ICaptureStateService states, ICapturePhotoService photos, ICaptureLocationCardService cards,
    ICapturePwaService operations, GTec.Procurix.Web.Areas.Pwa.Services.CaptureAiService ai, GTec.Procurix.Web.Areas.Inventory.Models.InventoryCodeDisplay display, IStringLocalizer<InventoryResource> text, ILogger<CaptureController> logger) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    private async Task UseAsync(CancellationToken ct) { if (!await access.HasAsync(Actor, CapturePermissions.Use, ct)) throw new CaptureRuleException("Permission"); }
    private string AutoName() => $"{text["Capture.Mobile.AutoName"].Value}｜{TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei")):yyyy/MM/dd HH:mm}｜{User.Identity?.Name ?? Actor}";
    private async Task<IActionResult> Run(Func<Task<IActionResult>> work)
    {
        if (!ModelState.IsValid) return BadRequest(new { code = "Input", message = text["Capture.Validation.Input"].Value });
        try { return await work(); }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            var code = ex is InventoryStorageException storageError ? storageError.Code : ex is CaptureRuleException r ? r.Code : ex is CaptureConcurrencyException or DbUpdateConcurrencyException ? "Concurrency" : "OperationFailed";
            logger.LogWarning(ex, "PWA Capture {Code}; trace {TraceId}", code, HttpContext.TraceIdentifier);
            return StatusCode(code == "Permission" ? 403 : code is "Concurrency" or "AiRunning" ? 409 : 400,
                new { code, message = text["Capture.Validation." + code,(ex as InventoryStorageException)?.Arguments ?? Array.Empty<object>()].Value, traceId = HttpContext.TraceIdentifier,
                    issues = (ex as CaptureRuleException)?.Validation?.Issues.Select(x => new { x.Code, severity = x.Severity.ToString(), x.Field, message = text[x.ResourceKey,x.Arguments ?? Array.Empty<object>()].Value }) });
        }
    }
    [HttpGet("/Pwa/Warehouse")]
    public Task<IActionResult> Warehouse(CancellationToken ct) => Run(async () => { await UseAsync(ct); return View(); });
    [HttpGet("")]
    public Task<IActionResult> Index(bool history = false, string? keyword = null, int page = 1, CancellationToken ct = default) => Run(async () => {
        await UseAsync(ct); page = Math.Clamp(page, 1, 100000); keyword = keyword?.Trim();
        var query = db.InventoryCaptureSessions.AsNoTracking().Where(x => !x.IsDeleted);
        if (!history) query = query.Where(x => x.StatusCode != "Completed" && x.StatusCode != "Archived");
        if (!string.IsNullOrEmpty(keyword)) query = query.Where(x => x.Name.Contains(keyword) || x.SessionCode.Contains(keyword));
        var total = await query.CountAsync(ct); var list = await query.OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt).ThenByDescending(x => x.Id).Skip((page - 1) * 20).Take(20).ToListAsync(ct);
        var users = await db.Users.AsNoTracking().Where(x => list.Select(s => s.CreatedBy).Contains(x.Id) || list.Select(s => s.ResponsibleUserId).Contains(x.Id)).Select(x => new { x.Id, x.UserName }).ToDictionaryAsync(x => x.Id, x => x.UserName ?? x.Id, ct);
        var counts = await db.InventoryCaptureDrafts.Where(x => list.Select(s => s.Id).Contains(x.SessionId) && !x.IsDeleted).GroupBy(x => x.SessionId).Select(g => new { Id = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        ViewBag.Users = users; ViewBag.Counts = counts; ViewBag.History = history; ViewBag.Keyword = keyword; ViewBag.Page = page; ViewBag.Total = total;
        return View(list);
    });
    [HttpPost("Create"), ValidateAntiForgeryToken]
    public Task<IActionResult> Create(string? name, int? locationId, string? locationNote, CancellationToken ct) => Run(async () => {
        var auto = string.IsNullOrWhiteSpace(name); var s = await sessions.CreateAsync(new(auto ? AutoName() : name, "PwaPhoto", Actor, auto, locationId, locationNote), Actor, ct);
        return RedirectToAction(nameof(Session), new { id = s.Id });
    });
    [HttpGet("Session/{id:int}")]
    public Task<IActionResult> Session(int id, CancellationToken ct) => Run(async () => { var s = await sessions.GetAsync(id, Actor, ct); return View(s); });
    [HttpGet("Context/{id:int}")]
    public Task<IActionResult> Context(int id, CancellationToken ct) => Run(async () => {
        var s = await sessions.GetAsync(id, Actor, ct);
        var location = s.PrimaryWarehouseLocationId.HasValue ? await db.WarehouseLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == s.PrimaryWarehouseLocationId, ct) : null;
        var bin = s.CurrentBinId.HasValue ? await db.WarehouseBins.AsNoTracking().SingleOrDefaultAsync(x => x.Id == s.CurrentBinId, ct) : null;
        var count = await db.InventoryCaptureDrafts.CountAsync(x => x.SessionId == id && !x.IsDeleted && x.StatusCode != "Converted", ct);
        var received = await db.InventoryCaptureDrafts.CountAsync(x => x.SessionId == id && x.StatusCode == "Converted", ct);
        var segment = await db.InventoryCaptureLocationCards.Where(x => x.SessionId == id).Select(x => (int?)x.SegmentOrder).MaxAsync(ct) ?? 0;
        return Json(new { session = s, version = Convert.ToBase64String(s.RowVersion), status = text["Capture.SessionStatus." + s.StatusCode].Value,
            locationName = location == null ? (s.PrimaryLocationSourceType == "LocationCard" ? text["Capture.Mobile.LocationCard"].Value + " #" + s.PrimaryLocationCardId : s.PrimaryLocationNote ?? text["Capture.Mobile.Unspecified"].Value) : location.LocationCode + " · " + location.LocationName,
            binName = bin?.BinCode ?? text["Bin.Loose"].Value, draftCount = count, directReceiveCount = received, nextSegment = segment + 1,
            canEdit = CaptureCodes.SessionEditable(s.StatusCode), canReceive = await access.HasAsync(Actor, CapturePermissions.DirectReceive, ct),
            canAi = await access.HasAsync(Actor, CapturePermissions.AiSingle, ct), canAiLog = await access.HasAsync(Actor, CapturePermissions.AiLog, ct),
            canRestore = await access.HasAsync(Actor, CapturePermissions.Restore, ct), canReview = await access.HasAsync(Actor, CapturePermissions.Review, ct) });
    });
    [HttpPost("Rename/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> Rename(int id, [FromBody] MobileRename input, CancellationToken ct) => Run(async () => {
        if (input.Regenerate) await operations.RegenerateNameAsync(id, input.Version, AutoName(), Actor, ct);
        else { var s = await sessions.GetAsync(id, Actor, ct); await sessions.UpdateAsync(id, input.Version, new(input.Name ?? "", s.ResponsibleUserId), Actor, ct); }
        return Json(new { ok = true });
    });
    [HttpPost("Defaults/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> Defaults(int id, [FromBody] CaptureDefaults input, CancellationToken ct) => Run(async () => { await operations.SetDefaultsAsync(id, input, Actor, ct); return Json(new { ok = true }); });
    [HttpPost("State/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> State(int id, [FromBody] MobileState input, CancellationToken ct) => Run(async () => { await states.ChangeSessionAsync(id, input.Version, input.Target, input.Reason, Actor, ct); return Json(new { ok = true }); });
    [HttpPost("NewDraft/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> NewDraft(int id, [FromBody] MobileVersion input, CancellationToken ct) => Run(async () => { var d = await drafts.CreateAsync(id, input.Version, new("PwaDirectReceive"), Actor, ct); return Json(new { draftId = d.Id }); });
    [HttpGet("Draft/{id:int}")]
    public Task<IActionResult> Draft(int id, CancellationToken ct) => Run(async () => {
        var d = await drafts.GetAsync(id, Actor, ct);
        var images = await db.InventoryCapturePhotos.AsNoTracking().Where(x => x.DraftId == id && !x.IsRemoved).OrderByDescending(x => x.IsPrimary).ThenBy(x => x.SortOrder).Select(x => new { x.Id, x.IsPrimary, x.SortOrder, x.CapturedAt, x.Latitude, x.Longitude, url = "/Pwa/Capture/Image/" + x.Id }).ToListAsync(ct);
        var item = d.ItemId.HasValue ? await db.ProductSkus.AsNoTracking().Where(x => x.Id == d.ItemId).Select(x => new { x.Id, code = x.SkuCode, name = x.SkuName ?? x.Product.ProductName, x.BaseUnitId, specification = x.Product.SpecificationSummary }).SingleOrDefaultAsync(ct) : null;
        var link = await db.CaptureDraftFormalReceiveLinks.AsNoTracking().Where(x => x.DraftId == id).Select(x => new { x.OpeningBalanceItemId, batchId = db.OpeningBalanceItems.Where(i => i.Id == x.OpeningBalanceItemId).Select(i => i.OpeningBalanceBatchId).First() }).FirstOrDefaultAsync(ct);
        return Json(new { draft = d, version = Convert.ToBase64String(d.RowVersion), status = text["Capture.DraftStatus." + d.StatusCode].Value, item, photos = images, formalLink = link, canEdit = !d.IsDeleted && !d.IsExcluded && CaptureCodes.DraftEditable(d.StatusCode) });
    });
    [HttpGet("Drafts/{id:int}")]
    public Task<IActionResult> Drafts(int id, string? status = null, string? q = null, string sort = "new", int page = 1, int pageSize = 50, CancellationToken ct = default) => Run(async () => {
        pageSize = Math.Clamp(pageSize, 10, 500);
        await sessions.GetAsync(id, Actor, ct); page = Math.Clamp(page, 1, 100000);
        var query = db.InventoryCaptureDrafts.AsNoTracking().Where(x => x.SessionId == id);
        if (status != "Deleted") query = query.Where(x => !x.IsDeleted);
        if (!string.IsNullOrEmpty(status)) query = query.Where(x => x.StatusCode == status);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(x => (x.Note != null && x.Note.Contains(q)) || db.ProductSkus.Any(i => i.Id == x.ItemId && (i.SkuCode.Contains(q) || (i.SkuName != null && i.SkuName.Contains(q)) || i.Product.ProductName.Contains(q))));
        var total = await query.CountAsync(ct);
        query = sort == "old" ? query.OrderBy(x => x.CapturedAt).ThenBy(x => x.Id) : sort == "manual" ? query.OrderBy(x => x.SortOrder).ThenBy(x => x.Id) : query.OrderByDescending(x => x.CapturedAt).ThenByDescending(x => x.Id);
        var data = await query.Skip((page - 1) * pageSize).Take(pageSize).Select(x => new { x.Id, x.StatusCode, x.ItemId, x.Quantity, x.UnitId, x.Note, x.WarehouseLocationId, x.BinId,
            x.CapturedAt, x.SortOrder, x.RowVersion, itemCode = db.ProductSkus.Where(i => i.Id == x.ItemId).Select(i => i.SkuCode).FirstOrDefault(),
            itemName = db.ProductSkus.Where(i => i.Id == x.ItemId).Select(i => i.SkuName ?? i.Product.ProductName).FirstOrDefault(),
            unitName = db.Units.Where(u => u.Id == x.UnitId).Select(u => u.UnitName).FirstOrDefault(),
            locationCode = db.WarehouseLocations.Where(l => l.Id == x.WarehouseLocationId).Select(l => l.LocationCode).FirstOrDefault(),
            binCode = db.WarehouseBins.Where(b => b.Id == x.BinId).Select(b => b.BinCode).FirstOrDefault(),
            photoId = db.InventoryCapturePhotos.Where(p => p.DraftId == x.Id && !p.IsRemoved).OrderByDescending(p => p.IsPrimary).ThenBy(p => p.SortOrder).Select(p => (int?)p.Id).FirstOrDefault() }).ToListAsync(ct);
        return Json(new { total, page, pageSize, rows = data.Select(x => new { x.Id, x.StatusCode, x.ItemId, x.Quantity, x.UnitId, x.Note, x.CapturedAt, x.SortOrder, x.itemCode, x.itemName, x.unitName, x.locationCode, x.binCode, x.photoId,
            version = Convert.ToBase64String(x.RowVersion), status = text["Capture.DraftStatus." + x.StatusCode].Value, canEdit = CaptureCodes.DraftEditable(x.StatusCode) }) });
    });
    [HttpPost("Save/{sessionId:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> Save(int sessionId, [FromBody] MobileBatch input, CancellationToken ct) => Run(async () => { await operations.BatchAsync(sessionId, input.Version, input.Changes, Actor, ct); return Json(new { ok = true }); });
    [HttpPost("Sort/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> Sort(int id, [FromBody] MobileSort input, CancellationToken ct) => Run(async () => { await operations.ReorderAsync(id, input.Version, input.Rows, Actor, ct); return Json(new { ok = true }); });
    [HttpPost("DraftState/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> DraftState(int id, [FromBody] MobileState input, CancellationToken ct) => Run(async () => {
        if (input.Target is not ("Restore" or "PendingReview" or "Deleted" or "Excluded")) throw new CaptureRuleException("Transition");
        if (input.Target == "Restore") await states.RestoreDraftAsync(id, input.Version, input.Reason ?? "", Actor, ct);
        else await states.ChangeDraftAsync(id, input.Version, input.Target, input.Reason, Actor, ct);
        return Json(new { ok = true });
    });
    [HttpPost("Photo/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> Photo(int id, [FromBody] MobilePhotoAction input, CancellationToken ct) => Run(async () => { await operations.PhotoAsync(id, input.Version, input.PhotoId, input.Remove, Actor, ct); return Json(new { ok = true }); });
    [HttpPost("Receive/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> Receive(int id, [FromBody] CaptureReceiveRequest input, CancellationToken ct) => Run(async () => { var receipt = await operations.ReceiveAsync(id, input, Actor, ct); return Json(receipt); });
    [HttpGet("Receipt/{id:int}")]
    public Task<IActionResult> Receipt(int id, CancellationToken ct) => Run(async () => {
        var draft = await drafts.GetAsync(id, Actor, ct);
        if (draft.StatusCode != "Converted") throw new CaptureRuleException("NotFound");
        var link = await db.CaptureDraftFormalReceiveLinks.AsNoTracking().SingleAsync(x => x.DraftId == id, ct);
        var item = await db.OpeningBalanceItems.AsNoTracking().SingleAsync(x => x.Id == link.OpeningBalanceItemId, ct);
        var batch = await db.OpeningBalanceBatches.AsNoTracking().SingleAsync(x => x.Id == item.OpeningBalanceBatchId, ct);
        var sku = await db.ProductSkus.AsNoTracking().SingleAsync(x => x.Id == item.ProductSkuId, ct);
        var location = await db.WarehouseLocations.AsNoTracking().SingleAsync(x => x.Id == item.WarehouseLocationId, ct);
        ViewBag.SessionId = draft.SessionId; ViewBag.ReceiveDate = batch.OpeningDate; await display.LoadAsync(ct); ViewBag.ReceiptSource = display.Type(batch.BatchType);
        return View(new CaptureReceiveReceipt(id, batch.Id, item.Id, batch.BatchCode, sku.SkuCode, link.Quantity, location.Id, location.LocationCode,item.BinId,await db.WarehouseBins.Where(b=>b.Id==item.BinId).Select(b=>b.BinCode).SingleOrDefaultAsync(ct)));
    });
    [HttpGet("Image/{id:int}")]
    public Task<IActionResult> Image(int id, bool preview = false, CancellationToken ct = default) => Run(async () => { var image = preview ? await photos.ReadPreviewAsync(id, Actor, ct) : await photos.ReadAsync(id, Actor, ct); return File(image.Content, image.ContentType); });
    [HttpPost("Upload/{id:int}"), ValidateAntiForgeryToken, RequestSizeLimit(22 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 22 * 1024 * 1024)]
    public Task<IActionResult> Upload(int id, IFormFile file, string clientUploadId, string sessionVersion, int? draftId, string? draftVersion,
        string photoType = "ItemPhoto", DateTimeOffset? capturedAt = null, decimal? latitude = null, decimal? longitude = null, decimal? accuracy = null, string? exifJson = null, IFormFile? preview = null, CancellationToken ct = default) => Run(async () => {
        if (photoType is not ("ItemPhoto" or "LocationCard")) throw new CaptureRuleException("PhotoType");
        if (file == null || string.IsNullOrEmpty(sessionVersion) || (draftId.HasValue && string.IsNullOrEmpty(draftVersion))) throw new CaptureRuleException("Input");
        await using var content = file.OpenReadStream();
        await using var previewContent = preview?.OpenReadStream();
        var receipt = await photos.UploadAsync(new(id, draftId, photoType, clientUploadId, file.FileName, content, capturedAt, latitude, longitude, accuracy, exifJson, false, sessionVersion, draftVersion, previewContent), Actor, ct);
        return Json(receipt);
    });
    [HttpPost("LocationCard/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> LocationCard(int id, [FromBody] MobileLocationCard input, CancellationToken ct) => Run(async () => {
        // A retry after a lost response returns the same card, rather than adding a second segment.
        await sessions.GetAsync(id, Actor, ct);
        var existing = await db.InventoryCaptureLocationCards.AsNoTracking().SingleOrDefaultAsync(x => x.SessionId == id && x.PhotoId == input.PhotoId, ct);
        var card = existing ?? await cards.CreateAsync(id, input.Version, input.PhotoId, new(input.Note, input.StartSequence, input.SegmentOrder, null, null), Actor, ct);
        return Json(new { cardId = card.Id });
    });
    [HttpGet("Lookup/{kind}")]
    public Task<IActionResult> Lookup(string kind, string? q = null, int? locationId = null, bool exact = false, string? selectedId = null, CancellationToken ct = default) => Run(async () => {
        await UseAsync(ct); q = (q ?? "").Trim(); if (q.Length > 200) throw new CaptureRuleException("Input");
        if (kind == "items") {
            var query = db.LiveProductSkus.AsNoTracking().Where(x => x.IsActive && x.Product.IsActive);
            if (int.TryParse(selectedId, out var itemId)) query = query.Where(x => x.Id == itemId);
            query = exact ? query.Where(x => x.Barcode == q || x.SkuCode == q) : query.Where(x => x.SkuCode.Contains(q) || (x.SkuName != null && x.SkuName.Contains(q)) || x.Product.ProductName.Contains(q) || (x.Barcode != null && x.Barcode.Contains(q)));
            return Json(await query.OrderBy(x => x.SkuCode).Take(100).Select(x => new { x.Id, code = x.SkuCode, name = x.SkuName ?? x.Product.ProductName, unitId = x.BaseUnitId, specification = x.Product.SpecificationSummary,
                currentStock = db.InventoryBalances.Where(b => b.ProductSkuId == x.Id && b.InventoryStatus == "Available").Sum(b => (decimal?)b.Quantity) ?? 0,
                recentReceiptTime = db.InventoryLots.Where(l => l.ProductSkuId == x.Id).Select(l => (DateTime?)l.ReceivedAt).Max() }).ToListAsync(ct));
        }
        if (kind == "bins") {
            if (!exact && !locationId.HasValue) return Json(Array.Empty<object>());
            var bins = db.WarehouseBins.AsNoTracking().Where(b => exact || (b.IsActive && b.Status == "Active"
                && b.CurrentWarehouseLocationId == locationId
                && db.WarehouseLocations.Any(l => l.Id == b.CurrentWarehouseLocationId && l.LocationType == "Level" && l.IsActive && db.Warehouses.Any(w => w.Id == l.WarehouseId && w.IsActive))));
            if (int.TryParse(selectedId, out var binId)) bins = bins.Where(b => b.Id == binId);
            bins = exact ? bins.Where(b => b.BinCode == q) : bins.Where(b => b.BinCode.Contains(q) || (b.BinName != null && b.BinName.Contains(q)));
            return Json(await bins.OrderBy(b => b.BinCode).Take(100).Select(b => new { b.Id, code = b.BinCode, name = b.BinName ?? b.BinCode,
                b.Status,b.IsActive, locationId = b.CurrentWarehouseLocationId,
                locationCode = db.WarehouseLocations.Where(l => l.Id == b.CurrentWarehouseLocationId).Select(l => l.LocationCode).FirstOrDefault(),
                warehouseId = db.WarehouseLocations.Where(l => l.Id == b.CurrentWarehouseLocationId).Select(l => (int?)l.WarehouseId).FirstOrDefault() }).ToListAsync(ct));
        }
        if (kind == "locations") {
            var query = from l in db.WarehouseLocations.AsNoTracking() join w in db.Warehouses.AsNoTracking() on l.WarehouseId equals w.Id
                where l.IsActive && w.IsActive && l.LocationType == "Level" select new { l.Id, l.LocationCode, l.LocationName, l.WarehouseId, w.WarehouseName };
            if (int.TryParse(selectedId, out var locationLookupId)) query = query.Where(x => x.Id == locationLookupId);
            query = exact ? query.Where(x => x.LocationCode == q) : query.Where(x => x.LocationCode.Contains(q) || x.LocationName.Contains(q));
            return Json(await query.OrderBy(x => x.LocationCode).Take(100).Select(x => new { x.Id, code = x.LocationCode, name = x.LocationName, warehouseId = x.WarehouseId, warehouseName = x.WarehouseName }).ToListAsync(ct));
        }
        if (kind == "units") return Json(await db.Units.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.SortOrder).ThenBy(x => x.UnitCode).Select(x => new { x.Id, code = x.UnitCode, name = x.UnitName }).ToListAsync(ct));
        if (kind == "sources") { await display.LoadAsync(ct); return Json(display.Options(InventoryCodes.ReceiptSourceCodeType).Select(x => new { id = x.Code, code = x.Code, name = x.Name })); }
        if (kind == "users") return Json(await db.Users.AsNoTracking().Where(x => x.UserName != null && (selectedId != null ? x.Id == selectedId : x.UserName.Contains(q))).OrderBy(x => x.UserName).Take(100).Select(x => new { id = x.Id, name = x.UserName }).ToListAsync(ct));
        throw new CaptureRuleException("Input");
    });
    private object AiView(GTec.Domain.Entities.InventoryCaptureAiExecution e) => new {
        e.Id, e.DraftId, e.ClientRequestId, e.RetryOfId, e.Provider, e.Model, e.Status, e.Stage, e.StartedAt, e.CompletedAt,
        e.CreatedBy, e.InputTokens, e.OutputTokens, e.CachedInputTokens, e.UsageAvailable, e.CostUsd, e.DurationMs, e.HttpStatusCode,
        error = e.ErrorCode == null ? null : text["Capture.Validation." + e.ErrorCode].Value,
        result = e.ResultJson == null ? null : System.Text.Json.JsonSerializer.Deserialize<CaptureAiResult>(e.ResultJson),
        photos = System.Text.Json.JsonSerializer.Deserialize<List<GTec.Procurix.Web.Areas.Pwa.Services.CaptureAiService.PhotoInput>>(e.PhotoSnapshotJson),
        usageEntityType = "InventoryCaptureAiExecution", usageEntityId = e.Id.ToString()
    };
    [HttpGet("AiProviders")]
    public Task<IActionResult> AiProviders(CancellationToken ct) => Run(async () => {
        await UseAsync(ct); if (!await access.HasAsync(Actor, CapturePermissions.AiSingle, ct)) throw new CaptureRuleException("Permission");
        return Json((await ai.Providers(ct)).Select(p => new { p.Code, p.Name, p.Model, eligible = p.SupportsVision && p.SupportsStructuredOutput && (p.Code.ToUpperInvariant() is "OPENAI" or "GEMINI" or "DEEPSEEK") }));
    });
    [HttpPost("AiStart/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> AiStart(int id, [FromBody] CaptureAiStart input, CancellationToken ct) => Run(async () => Json(AiView(await ai.Start(id, input, User, ct))));
    [HttpGet("AiStatus/{requestId:guid}")]
    public Task<IActionResult> AiStatus(Guid requestId, CancellationToken ct) => Run(async () => Json(AiView(await ai.Status(requestId, User, ct))));
    [HttpGet("AiHistory/{id:int}")]
    public Task<IActionResult> AiHistory(int id, int page = 1, CancellationToken ct = default) => Run(async () => { var h = await ai.History(id, page, User, ct); return Json(new { total = h.Total, rows = h.Rows.Select(AiView) }); });
    [HttpPost("AiApply/{id:int}"), ValidateAntiForgeryToken]
    public Task<IActionResult> AiApply(int id, [FromBody] CaptureAiApply input, CancellationToken ct) => Run(async () => Json(new { applied = await ai.Apply(id, input, User, ct) }));
    public sealed record MobileVersion(string Version);
    public sealed record MobileRename(string Version, string? Name, bool Regenerate);
    public sealed record MobileState(string Version, string Target, string? Reason);
    public sealed record MobilePhotoAction(string Version, int PhotoId, bool Remove);
    public sealed record MobileBatch(string Version, IReadOnlyList<CaptureDraftChange> Changes);
    public sealed record MobileSort(string Version, IReadOnlyList<CaptureSortRow> Rows);
    public sealed record MobileLocationCard(string Version, int PhotoId, int StartSequence, int SegmentOrder, string? Note);
}
