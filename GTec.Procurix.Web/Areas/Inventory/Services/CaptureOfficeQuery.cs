using System.Text.Json;
using GTec.Application.Inventory.Capture;
using GTec.Infrastructure.Persistence;
using GTec.Infrastructure.Persistence.Configurations;
using GTec.Procurix.Web.Areas.Inventory.Models;
using Microsoft.EntityFrameworkCore;
namespace GTec.Procurix.Web.Areas.Inventory.Services;
public sealed class CaptureOfficeQuery(ApplicationDbContext db, ICaptureAccessService access)
{
 public async Task Require(string actor, string permission = GTec.Domain.Inventory.CapturePermissions.Use, CancellationToken ct=default) {
  if (!await access.HasAsync(actor,GTec.Domain.Inventory.CapturePermissions.Use,ct) || !await access.HasAsync(actor,permission,ct)) throw new CaptureRuleException("Permission");
 }
 public IQueryable<CaptureOfficeRow> Rows(string actor, bool mine)
 {
  return from d in db.InventoryCaptureDrafts.AsNoTracking()
   join s in db.InventoryCaptureSessions.AsNoTracking() on d.SessionId equals s.Id
   let responsible = d.ResponsibleUserId ?? s.ResponsibleUserId
   let last = db.InventoryCaptureAiExecutions.Where(e=>e.DraftId==d.Id).OrderByDescending(e=>e.Id).FirstOrDefault()
   let missing = d.ItemId==null || d.Quantity==null || d.Quantity<=0 || d.UnitId==null || d.WarehouseId==null || d.WarehouseLocationId==null
   let invalid = missing || !db.LiveProductSkus.Any(i=>i.Id==d.ItemId && i.IsActive && i.Product.IsActive && i.Product.InternalProfile != null && i.Product.InternalProfile.IsStockItem && i.BaseUnitId==d.UnitId)
    || !db.Units.Any(u=>u.Id==d.UnitId && u.IsActive) || !db.Warehouses.Any(w=>w.Id==d.WarehouseId && w.IsActive)
    || !db.WarehouseLocations.Any(l=>l.Id==d.WarehouseLocationId && l.WarehouseId==d.WarehouseId && l.IsActive && l.LocationType=="Level")
    || (d.BinId!=null && !db.WarehouseBins.Any(b=>b.Id==d.BinId && b.IsActive && b.Status=="Active" && b.CurrentWarehouseLocationId==d.WarehouseLocationId))
   where !s.IsDeleted && (s.SourceType=="PwaPhoto" || s.SourceType=="PwaDirectReceive" || s.SourceType=="OfficePhotoUpload"||s.SourceType=="HandwrittenAiImport") && (!mine || responsible==actor)
   select new CaptureOfficeRow {
    Id=d.Id, SessionId=s.Id,SessionName=s.Name,SessionStatus=s.StatusCode,SessionVersion=Convert.ToBase64String(s.RowVersion),Status=d.StatusCode,
    AiStatus=last==null?"None":last.Status,AiResult=last==null?null:last.ResultJson,
    ItemId=d.ItemId,ItemCode=db.ProductSkus.Where(i=>i.Id==d.ItemId).Select(i=>i.SkuCode).FirstOrDefault(),ItemName=db.ProductSkus.Where(i=>i.Id==d.ItemId).Select(i=>i.SkuName??i.Product.ProductName).FirstOrDefault(),
    Quantity=d.Quantity,UnitId=d.UnitId,Unit=db.Units.Where(u=>u.Id==d.UnitId).Select(u=>u.UnitName).FirstOrDefault(),
    LocationId=d.WarehouseLocationId,Location=db.WarehouseLocations.Where(l=>l.Id==d.WarehouseLocationId).Select(l=>l.LocationCode).FirstOrDefault(),Bin=db.WarehouseBins.Where(b=>b.Id==d.BinId).Select(b=>b.BinCode).FirstOrDefault(),
    Responsible=responsible,ResponsibleName=db.Users.Where(u=>u.Id==responsible).Select(u=>u.UserName).FirstOrDefault(),Source=d.SourceType,CapturedAt=d.CapturedAt,UpdatedAt=d.UpdatedAt,RowVersion=d.RowVersion,
    PhotoId=db.InventoryCapturePhotos.Where(p=>p.DraftId==d.Id&&!p.IsRemoved&&p.ProcessedStoragePath!=null).OrderByDescending(p=>p.IsPrimary).ThenBy(p=>p.SortOrder).Select(p=>(int?)p.Id).FirstOrDefault(),
    Missing=missing,Errors=invalid,Excluded=d.IsExcluded,Deleted=d.IsDeleted,Converted=d.StatusCode=="Converted"||d.ConvertedAt!=null,
    Ready=d.StatusCode=="Reviewed"&&!invalid&&!d.IsDeleted&&!d.IsExcluded&&d.ConvertedAt==null && s.StatusCode=="Reviewing" && !db.CaptureDraftFormalReceiveLinks.Any(l=>l.DraftId==d.Id)
   };
 }
 public async Task<bool> Mine(string actor,bool mine,CancellationToken ct) => mine || !await access.HasAsync(actor,GTec.Domain.Inventory.CapturePermissions.ManageAll,ct);
 public async Task<CaptureOfficePage> List(CaptureOfficeFilter f,string actor,CancellationToken ct)
 {
  await Require(actor,ct:ct);f.Mine=await Mine(actor,f.Mine,ct); f.Q=f.Q?.Trim(); if(f.Q?.Length>200)throw new CaptureRuleException("Input");
  f.Page=Math.Clamp(f.Page,1,100000); f.PageSize=new[]{10,25,50,100}.Contains(f.PageSize)?f.PageSize:25;
  if(f.Deleted)await Require(actor,GTec.Domain.Inventory.CapturePermissions.Restore,ct);
  var q=Rows(actor,f.Mine).Where(x=>x.Deleted==f.Deleted);
  if(f.Session.HasValue)q=q.Where(x=>x.SessionId==f.Session);
  if(!string.IsNullOrEmpty(f.Q))q=q.Where(x=>x.SessionName.Contains(f.Q)||(x.ItemCode!=null&&x.ItemCode.Contains(f.Q))||(x.ItemName!=null&&x.ItemName.Contains(f.Q))||(x.Location!=null&&x.Location.Contains(f.Q))||(x.Bin!=null&&x.Bin.Contains(f.Q))||(x.ResponsibleName!=null&&x.ResponsibleName.Contains(f.Q))||db.InventoryCaptureDrafts.Any(d=>d.Id==x.Id&&d.Note!=null&&d.Note.Contains(f.Q)));
  if(f.SessionStatus=="Pending")q=q.Where(x=>x.SessionStatus=="Collecting"||x.SessionStatus=="PendingReview");else if(!string.IsNullOrEmpty(f.SessionStatus))q=q.Where(x=>x.SessionStatus==f.SessionStatus);
  if(!string.IsNullOrEmpty(f.DraftStatus))q=q.Where(x=>x.Status==f.DraftStatus);
  if(f.AiStatus=="Failed")q=q.Where(x=>x.AiStatus=="Failed"||x.AiStatus=="TimedOut"||x.AiStatus=="Interrupted");else if(!string.IsNullOrEmpty(f.AiStatus))q=q.Where(x=>x.AiStatus==f.AiStatus);
  if(!string.IsNullOrEmpty(f.Responsible))q=q.Where(x=>x.Responsible==f.Responsible);
  if(!string.IsNullOrEmpty(f.Source))q=q.Where(x=>x.Source==f.Source);
  if(f.Location.HasValue)q=q.Where(x=>db.InventoryCaptureDrafts.Any(d=>d.Id==x.Id&&d.WarehouseLocationId==f.Location));
  if(f.Bin.HasValue)q=q.Where(x=>db.InventoryCaptureDrafts.Any(d=>d.Id==x.Id&&d.BinId==f.Bin));
  if(f.From.HasValue){var start=f.From.Value.Date.AddHours(-8);q=q.Where(x=>x.CapturedAt>=start);}
  if(f.To.HasValue){var end=f.To.Value.Date.AddDays(1).AddHours(-8);q=q.Where(x=>x.CapturedAt<end);}
  if(f.Ready.HasValue)q=q.Where(x=>x.Ready==f.Ready);
  if(f.Errors.HasValue)q=q.Where(x=>x.Errors==f.Errors);
  if(f.Missing.HasValue)q=q.Where(x=>x.Missing==f.Missing);
  if(f.Excluded.HasValue)q=q.Where(x=>x.Excluded==f.Excluded);
  if(f.Converted.HasValue)q=q.Where(x=>x.Converted==f.Converted);
  var total=await q.CountAsync(ct);f.Page=Math.Min(f.Page,Math.Max(1,(total+f.PageSize-1)/f.PageSize));
  q=f.Sort switch {"old"=>q.OrderBy(x=>x.CapturedAt).ThenBy(x=>x.Id),"item"=>q.OrderBy(x=>x.ItemCode).ThenBy(x=>x.Id),"session"=>q.OrderBy(x=>x.SessionId).ThenBy(x=>x.Id),_=>q.OrderByDescending(x=>x.UpdatedAt??x.CapturedAt).ThenByDescending(x=>x.Id)};
  var rows=await q.Skip((f.Page-1)*f.PageSize).Take(f.PageSize).ToListAsync(ct);
  foreach(var row in rows){if(row.AiResult!=null){try{row.SuggestedItem=JsonSerializer.Deserialize<CaptureAiResult>(row.AiResult)?.ItemName;}catch(JsonException){}}row.AiResult=null;}
  return new(f,total,rows);
 }
 public async Task<object> Dashboard(string actor,bool mine,CancellationToken ct)
 {
  await Require(actor,ct:ct); mine=await Mine(actor,mine,ct);var q=Rows(actor,mine).Where(x=>!x.Deleted);
  var counts=await q.GroupBy(x=>1).Select(g=>new{Drafts=g.Count(),WaitingAi=g.Count(x=>x.AiStatus=="None"&&!x.Excluded&&!x.Converted),AiFailed=g.Count(x=>x.AiStatus=="Failed"||x.AiStatus=="TimedOut"||x.AiStatus=="Interrupted"),Pending=g.Count(x=>x.Status=="PendingReview"),Reviewed=g.Count(x=>x.Status=="Reviewed"),Missing=g.Count(x=>x.Missing),Ready=g.Count(x=>x.Ready),Converted=g.Count(x=>x.Converted)}).FirstOrDefaultAsync(ct);
  var sessions=db.InventoryCaptureSessions.AsNoTracking().Where(s=>!s.IsDeleted&&(s.SourceType=="PwaPhoto"||s.SourceType=="PwaDirectReceive"||s.SourceType=="OfficePhotoUpload"||s.SourceType=="HandwrittenAiImport")&&(!mine||s.ResponsibleUserId==actor||db.InventoryCaptureDrafts.Any(d=>d.SessionId==s.Id&&(d.ResponsibleUserId??s.ResponsibleUserId)==actor)));
  return new{mine,counts,sessions=await sessions.GroupBy(x=>x.StatusCode).Select(g=>new{status=g.Key,count=g.Count()}).ToListAsync(ct),recent=await sessions.OrderByDescending(x=>x.UpdatedAt??x.CreatedAt).Take(8).Select(x=>new{x.Id,x.Name,x.StatusCode,x.ResponsibleUserId}).ToListAsync(ct)};
 }
}
